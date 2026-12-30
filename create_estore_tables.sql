-- ============================================================================
-- eStore phase 1: separate product catalogue + admin store-scoping (PostgreSQL).
--
-- WHEN TO RUN: Not needed on a fresh/empty DB (startup EnsureCreated() builds
-- these automatically). Use ONLY to add these to a database that already has the
-- schema from a build predating the eStore feature. Idempotent and safe to re-run.
--   docker compose exec -T db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < create_estore_tables.sql
-- ============================================================================

-- 1) Admin store-scope column on the users table (null = unscoped / customer).
ALTER TABLE "AspNetUsers" ADD COLUMN IF NOT EXISTS "AdminStore" integer NULL;

-- 2) eStore products (fully separate from "Books").
CREATE TABLE IF NOT EXISTS "EstoreProducts" (
    "Id"               varchar(100) PRIMARY KEY,
    "Slug"             varchar(300) NOT NULL,
    "Name"             varchar(300) NOT NULL,
    "ShortDescription" text         NOT NULL DEFAULT '',
    "Description"      text         NOT NULL DEFAULT '',
    "Brand"            text         NOT NULL DEFAULT '',
    "CategoryId"      text         NOT NULL DEFAULT '',
    "CategoryPath"    text         NOT NULL DEFAULT '[]',
    "Collection"      text         NOT NULL DEFAULT '',
    "Currency"        text         NOT NULL DEFAULT 'INR',
    "Price"           numeric(12,2) NOT NULL DEFAULT 0,
    "PriceMinor"      integer      NOT NULL DEFAULT 0,
    "Mrp"             numeric(12,2) NULL,
    "PriceUsd"        numeric(12,2) NULL,
    "PriceMinorUsd"   integer      NULL,
    "Sku"             text         NOT NULL DEFAULT '',
    "ProductCode"     text         NOT NULL DEFAULT '',
    "Availability"    integer      NOT NULL DEFAULT 0,
    "Stock"           integer      NULL,
    "TrackInventory"  boolean      NOT NULL DEFAULT false,
    "ShippingNote"    text         NOT NULL DEFAULT '',
    "Image"           text         NOT NULL DEFAULT '',
    "BackImage"       text         NOT NULL DEFAULT '',
    "Images"          text         NOT NULL DEFAULT '[]',
    "Status"          integer      NOT NULL DEFAULT 0,
    "Featured"        boolean      NOT NULL DEFAULT false,
    "SearchText"      text         NOT NULL DEFAULT '',
    "CreatedAt"       timestamp with time zone NOT NULL DEFAULT now(),
    "UpdatedAt"       timestamp with time zone NOT NULL DEFAULT now(),
    "DeletedAt"       timestamp with time zone NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_EstoreProducts_Slug"     ON "EstoreProducts" ("Slug");
CREATE INDEX        IF NOT EXISTS "IX_EstoreProducts_Status"   ON "EstoreProducts" ("Status");
CREATE INDEX        IF NOT EXISTS "IX_EstoreProducts_Category" ON "EstoreProducts" ("CategoryId");
CREATE INDEX        IF NOT EXISTS "IX_EstoreProducts_Featured" ON "EstoreProducts" ("Featured");
