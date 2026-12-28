-- ============================================================================
-- Google Sign-In: add the GoogleId column to AspNetUsers (PostgreSQL). Idempotent.
-- Run on the VPS once before/after deploying the Google Sign-In build:
--   docker compose exec -T db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < create_google_signin.sql
-- ============================================================================
ALTER TABLE "AspNetUsers" ADD COLUMN IF NOT EXISTS "GoogleId" text NULL;
