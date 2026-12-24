-- ============================================================================
-- International Orders & Payment Adjustment System — schema (PostgreSQL).
--
-- WHEN TO RUN THIS: You do NOT need this for a normal deploy. On a fresh/empty
-- database the app's startup EnsureCreated() builds ALL tables (adjustments
-- included), so this script is unnecessary there. Use it ONLY to graft the
-- adjustment tables onto a database that ALREADY has a populated Orders table
-- from an older build that predates this feature.
--
-- Idempotent and safe to re-run. Enum columns are stored as integer to match the
-- EF Core model (e.g. Status/Kind), NOT as text — see the inline enum legends.
--   docker compose exec -T db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < create_adjustments_tables.sql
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
    "Status"                integer       NOT NULL DEFAULT 0,  -- AdjustmentStatus: 0=pending 1=paid 2=cancelled 3=refunded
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
    "Kind"         integer      NOT NULL DEFAULT 0,  -- PaymentKind: 0=initial 1=adjustment
    "AmountMinor"  integer      NOT NULL DEFAULT 0,
    "Currency"     varchar(3)   NOT NULL DEFAULT 'INR',
    "Status"       integer      NOT NULL DEFAULT 0,  -- PaymentRecordStatus: 0=pending 1=succeeded 2=failed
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
    o."Id", 0, o."TotalMinor", o."Currency",
    1, o."PaymentProvider", o."PaymentReference", o."CreatedAt", o."UpdatedAt"
FROM "Orders" o
WHERE o."PaymentStatus" = 1  -- PaymentStatus.Succeeded
  AND NOT EXISTS (
      SELECT 1 FROM "OrderPayments" p WHERE p."OrderId" = o."Id" AND p."Kind" = 0  -- PaymentKind.Initial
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
