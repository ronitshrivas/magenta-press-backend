-- create_book_spine_image.sql
-- Adds the SpineImage column to "Books" for the book spine-photo feature.
-- Idempotent (ADD COLUMN IF NOT EXISTS). Run BEFORE restarting the new container,
-- per the deploy discipline (EnsureCreated never alters an existing table).

BEGIN;

ALTER TABLE "Books" ADD COLUMN IF NOT EXISTS "SpineImage" text NOT NULL DEFAULT '';

COMMIT;
