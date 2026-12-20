-- Shipping zones (country groups + flat rates). PostgreSQL. Idempotent.
CREATE TABLE IF NOT EXISTS "ShippingZones" (
    "Id"                         serial        PRIMARY KEY,
    "Name"                       varchar(120)  NOT NULL,
    "CountryCodes"               text          NOT NULL DEFAULT '[]',
    "RateMinor"                  integer       NOT NULL DEFAULT 0,
    "RateMinorUsd"               integer       NULL,
    "FreeShippingThresholdMinor" integer       NULL,
    "DeliveryEstimate"           varchar(200)  NOT NULL DEFAULT '',
    "IsServiceable"              boolean       NOT NULL DEFAULT true,
    "IsDefault"                  boolean       NOT NULL DEFAULT false,
    "UpdatedAt"                  timestamp with time zone NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS "IX_ShippingZones_IsDefault" ON "ShippingZones" ("IsDefault");
