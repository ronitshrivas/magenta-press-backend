# International Orders & Payment Adjustment System

Backend implementation of dual-currency ordering and the post-checkout shipping-adjustment
/ outstanding-balance payment flow. **Backend only** — frontend wiring is separate.

## What was added

### Dual-currency (USD/INR by destination)
- Checkout currency is decided by the shipping **destination**: India → INR, everywhere else → USD
  (`CommerceRules.CurrencyForCountry`). The quote endpoint honors an explicit `currency` param.
- Each line is priced in the order currency via `CommerceRules.UnitPriceMinorFor`, using the book's
  `PriceMinorUsd` for USD (falling back to the INR minor price when a USD price is not set).
- The order's `Currency` and `OriginalTotalMinor` (frozen pre-adjustment total) are snapshotted at checkout.

### Adjustments, payments, refunds (append-only ledger)
- `OrderAdjustment` — a shipping adjustment raised by admin. `AmountMinor = Actual - Original`.
  Positive ⇒ customer owes more; negative ⇒ refund; zero ⇒ no money moves.
- `OrderPayment` — append-only payment ledger. The **initial** checkout payment and **every**
  adjustment payment are separate rows; the original is never overwritten (spec §8).
- `OrderRefund` — money-out records (e.g. actual shipping lower than estimate).

### Order workflow
`Confirmed → Processing → [AwaitingAdjustmentPayment if owed] → ReadyForDispatch → Shipped → Delivered`.
Two new statuses: `awaiting_adjustment_payment`, `ready_for_dispatch`.
**Fulfilment gate:** an order with `OutstandingMinor > 0` cannot be moved to `ready_for_dispatch`
or `shipped` (returns 409 `OUTSTANDING_BALANCE`).

### Payment integrity
- Multiple adjustments per order supported.
- Partial refunds (actual < estimated) recorded.
- Razorpay webhook now settles **adjustment** payments too (matched by `OrderPayment.ProviderRef`),
  with the same signature verification + idempotency ledger as initial payments.
- Secure, high-entropy single-use token for the emailed "pay outstanding" link.

## New API endpoints

### Admin (requires the `orders` capability)
| Method | Path | Purpose |
|---|---|---|
| GET  | `/api/admin/orders/{orderId}/summary` | Financial summary (§9) |
| POST | `/api/admin/orders/{orderId}/adjustments` | Create adjustment (§4) |
| POST | `/api/admin/orders/{orderId}/adjustments/{adjustmentId}/cancel` | Cancel a pending adjustment |
| POST | `/api/admin/orders/{orderId}/adjustments/{adjustmentId}/resend` | Re-send payment-request email |

`CreateAdjustmentRequest`: `{ originalShippingMinor, actualShippingMinor, reason, adminRemarks?, sendPaymentRequest }`
The outstanding/refund amount is computed server-side — never taken from the client.

### Customer (authenticated — their own order)
| Method | Path | Purpose |
|---|---|---|
| GET  | `/api/orders/{id}/summary` | Order financial summary |
| POST | `/api/orders/{id}/pay-outstanding` | Begin paying the outstanding balance |

### Public (secure token from the emailed link)
| Method | Path | Purpose |
|---|---|---|
| GET  | `/api/adjustment-payments?token=...` | View what is owed (no login) |
| POST | `/api/adjustment-payments` body `{ token }` | Begin paying via the secure link |

The pay endpoints return `OutstandingPaymentDto { provider, providerRef, amountMinor, currency, settled }`.
For Razorpay, open Checkout with `providerRef` (the Razorpay order id); the webhook confirms capture.
For the `test` provider, `settled: true` and the order advances immediately.

## Swagger
Enabled in all environments at `/swagger`:
- Live test (tunnel): `https://api.mybaato.com/swagger`
- Production (after cutover): `https://api.magentapress.in/swagger`
- Local: `http://localhost:5005/swagger`

## Config
```
Adjustments__PaymentBaseUrl   # storefront base URL for the secure link, e.g. https://www.magentapress.in
```
(Add to the server `.env` / docker-compose `api.environment`. Defaults to http://localhost:3000.)

## Database migration (run ONCE on the VPS before deploying the new image)
The app uses `EnsureCreated()` for fresh DBs, which does NOT alter an existing schema. Apply the
idempotent script to your running Postgres:
```bash
cd ~/magenta-press
docker compose exec -T db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" < create_adjustments_tables.sql
```
It: adds `Orders.OriginalTotalMinor` (backfilled from `TotalMinor`), creates `OrderAdjustments`,
`OrderPayments`, `OrderRefunds`, and backfills an `initial` payment row for every already-paid order
so summaries balance. Safe to re-run.

## Local test flow (Payments:Provider = "test")
1. `Payments__Provider=test`, create a cart, check out to a **non-India** address → order in USD,
   initial payment `succeeded`, status `confirmed`.
2. `POST /api/admin/orders/{id}/adjustments` with `originalShippingMinor:1500, actualShippingMinor:2200,
   reason:"Courier reweigh"` → adjustment amount 700, order → `awaiting_adjustment_payment`.
3. `GET /api/orders/{id}/summary` → `outstandingMinor: 700`.
4. Try `PATCH /api/admin/orders/{id}` `{ status:"shipped" }` → 409 `OUTSTANDING_BALANCE` (gate works).
5. `POST /api/orders/{id}/pay-outstanding` → `settled:true` (test provider) → order → `ready_for_dispatch`.
6. `GET .../summary` → `outstandingMinor: 0`, payments list shows initial + adjustment rows.
7. `PATCH { status:"shipped" }` now succeeds.

For a lower-actual case (`actualShippingMinor < originalShippingMinor`) the adjustment is created
as `refunded` and an `OrderRefund` row appears in the summary; no customer payment is requested.
