-- ============================================================================
-- International Orders & Payment Adjustment System — schema (PostgreSQL).
-- Idempotent: safe to run repeatedly. Matches the EF Core model so the running
-- app (which uses EnsureCreated for a fresh DB) and an existing production DB
-- converge on the same shape. Run this on the VPS Postgres before deploying the
-- image that contains the adjustment feature:
--   docker compose exec -T db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" < create_adjustments_tables.sql
-- ============================================================================

-- 1) New column on Orders: the frozen pre-adjustment total. Backfill existing
--    rows from TotalMinor so historical orders keep a correct "original total".
ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "OriginalTotalMinor" integer NOT NULL DEFAULT 0;
UPDATE "Orders" SET "OriginalTotalMinor" = "TotalMinor" WHERE "OriginalTotalMinor" = 0;

-- 2) Shipping / order adjustments raised after checkout.
CREATE TABLE IF NOT EXISTS "OrderAdjustments" (
    "Id"                    varchar(64)   PRIMARY KEY,
    "OrderId"               text          NOT NULL,
    "Currency"              varchar(3)    NOT NULL DEFAULT 'INR',
    "OriginalShippingMinor" integer       NOT NULL DEFAULT 0,
    "ActualShippingMinor"   integer       NOT NULL DEFAULT 0,
    "AmountMinor"           integer       NOT NULL DEFAULT 0,
    "Reason"                varchar(500)  NOT NULL DEFAULT '',
    "AdminRemarks"          varchar(2000) NULL,
    "Status"                text          NOT NULL DEFAULT 'pending',
    "PaymentToken"          varchar(128)  NULL,
    "CreatedBy"             varchar(200)  NOT NULL DEFAULT '',
    "CreatedAt"             timestamp with time zone NOT NULL DEFAULT now(),
    "SettledAt"             timestamp with time zone NULL,
    CONSTRAINT "FK_OrderAdjustments_Orders_OrderId"
        FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS "IX_OrderAdjustments_OrderId" ON "OrderAdjustments" ("OrderId");
CREATE INDEX IF NOT EXISTS "IX_OrderAdjustments_Status"  ON "OrderAdjustments" ("Status");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_OrderAdjustments_PaymentToken"
    ON "OrderAdjustments" ("PaymentToken");

-- 3) Append-only payment ledger: the initial checkout payment plus every
--    adjustment payment. The original payment record is never overwritten.
CREATE TABLE IF NOT EXISTS "OrderPayments" (
    "Id"           varchar(64)  PRIMARY KEY,
    "OrderId"      text         NOT NULL,
    "AdjustmentId" varchar(64)  NULL,
    "Kind"         text         NOT NULL DEFAULT 'initial',
    "AmountMinor"  integer      NOT NULL DEFAULT 0,
    "Currency"     varchar(3)   NOT NULL DEFAULT 'INR',
    "Status"       text         NOT NULL DEFAULT 'pending',
    "Provider"     varchar(40)  NOT NULL DEFAULT 'disabled',
    "ProviderRef"  varchar(200) NULL,
    "CreatedAt"    timestamp with time zone NOT NULL DEFAULT now(),
    "CapturedAt"   timestamp with time zone NULL,
    CONSTRAINT "FK_OrderPayments_Orders_OrderId"
        FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_OrderPayments_OrderAdjustments_AdjustmentId"
        FOREIGN KEY ("AdjustmentId") REFERENCES "OrderAdjustments" ("Id") ON DELETE NO ACTION
);
CREATE INDEX IF NOT EXISTS "IX_OrderPayments_OrderId"      ON "OrderPayments" ("OrderId");
CREATE INDEX IF NOT EXISTS "IX_OrderPayments_AdjustmentId" ON "OrderPayments" ("AdjustmentId");
CREATE INDEX IF NOT EXISTS "IX_OrderPayments_Provider_ProviderRef"
    ON "OrderPayments" ("Provider", "ProviderRef");

-- 3b) Backfill: create an initial payment row for every existing PAID order so the
--     ledger is complete and the admin summary balances for historical orders.
--     Only runs where no initial payment row exists yet (idempotent).
INSERT INTO "OrderPayments" ("Id", "OrderId", "Kind", "AmountMinor", "Currency",
                             "Status", "Provider", "ProviderRef", "CreatedAt", "CapturedAt")
SELECT
    md5(o."Id" || '-initial-backfill'),
    o."Id", 'initial', o."TotalMinor", o."Currency",
    'succeeded', o."PaymentProvider", o."PaymentReference", o."CreatedAt", o."UpdatedAt"
FROM "Orders" o
WHERE o."PaymentStatus" = 'succeeded'
  AND NOT EXISTS (
      SELECT 1 FROM "OrderPayments" p WHERE p."OrderId" = o."Id" AND p."Kind" = 'initial'
  );

-- 4) Refunds (money out), e.g. when actual shipping was lower than the estimate.
CREATE TABLE IF NOT EXISTS "OrderRefunds" (
    "Id"           varchar(64)  PRIMARY KEY,
    "OrderId"      text         NOT NULL,
    "AdjustmentId" varchar(64)  NULL,
    "AmountMinor"  integer      NOT NULL DEFAULT 0,
    "Currency"     varchar(3)   NOT NULL DEFAULT 'INR',
    "Reason"       varchar(500) NOT NULL DEFAULT '',
    "Provider"     varchar(40)  NOT NULL DEFAULT 'manual',
    "ProviderRef"  varchar(200) NULL,
    "CreatedBy"    varchar(200) NOT NULL DEFAULT '',
    "CreatedAt"    timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT "FK_OrderRefunds_Orders_OrderId"
        FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS "IX_OrderRefunds_OrderId"      ON "OrderRefunds" ("OrderId");
CREATE INDEX IF NOT EXISTS "IX_OrderRefunds_AdjustmentId" ON "OrderRefunds" ("AdjustmentId");

-- Done.
