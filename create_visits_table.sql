-- Creates the Visits table for visitor analytics (PostgreSQL).
-- Safe to run once on the existing database; uses IF NOT EXISTS so re-running is harmless.
CREATE TABLE IF NOT EXISTS "Visits" (
    "Id"          bigserial     PRIMARY KEY,
    "Path"        varchar(2048) NOT NULL DEFAULT '',
    "Referrer"    varchar(2048) NULL,
    "UserAgent"   varchar(1024) NULL,
    "SessionId"   varchar(100)  NULL,
    "VisitorHash" varchar(64)   NOT NULL DEFAULT '',
    "UserId"      text          NULL,
    "CreatedAt"   timestamp with time zone NOT NULL DEFAULT now(),
    "VisitDate"   date          NOT NULL DEFAULT CURRENT_DATE
);

CREATE INDEX IF NOT EXISTS "IX_Visits_CreatedAt"   ON "Visits" ("CreatedAt");
CREATE INDEX IF NOT EXISTS "IX_Visits_VisitDate"   ON "Visits" ("VisitDate");
CREATE INDEX IF NOT EXISTS "IX_Visits_Path"        ON "Visits" ("Path");
CREATE INDEX IF NOT EXISTS "IX_Visits_VisitorHash" ON "Visits" ("VisitorHash");
