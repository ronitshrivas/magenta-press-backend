-- verify_magenta_products.sql
-- Read-only checks to confirm the 72-book import landed correctly.
-- Run the same way:
--   docker compose exec -T db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < verify_magenta_products.sql

\echo '=== 1. Row counts (expect Books >= 72, Editions >= 332 for this batch) ==='
SELECT
  (SELECT COUNT(*) FROM "Books")                                   AS total_books,
  (SELECT COUNT(*) FROM "Books" WHERE "Publisher" = 'MagentaPress') AS magentapress_books,
  (SELECT COUNT(*) FROM "Editions")                                AS total_editions;

\echo ''
\echo '=== 2. The 72 imported ids actually present (expect 72) ==='
SELECT COUNT(*) AS imported_ids_found
FROM "Books"
WHERE "Id" IN ('8304','8303','8302','8301','8300','8299','8298','8297','8295','8294',
 '8293','8292','8291','8290','8285','8284','8283','8281','8280','8278','8277','8276',
 '8275','8274','8273','8272','8270','8268','8266','8265','8264','8263','8262','8261',
 '8260','8259','8256','8255','8254','8253','8252','8250','8249','8248','8247','8243',
 '8241','8240','8239','8238','8237','8234','8217','8152','8151','8143','8141','8117',
 '8107','8106','8105','8100','8088','8086','8085','8084','8083','8082','8081','8080',
 '8079','8078');

\echo ''
\echo '=== 3. Published books by language (expect English 23, Kannada 10, Gujarati 6, Marathi 6, Bengali 5, Hindi 5, Tamil 4, Telugu 4, Punjabi 2, Malayalam 2, Assamese/German/Italian/Oriya/Spanish 1) ==='
SELECT "Language", COUNT(*) AS books
FROM "Books"
WHERE "Status" = 0
GROUP BY "Language"
ORDER BY books DESC, "Language";

\echo ''
\echo '=== 4. Category / language product-count columns refreshed ==='
SELECT "Id" AS category, "ProductCount" FROM "Categories" WHERE "Id" = 'books';
SELECT "Name" AS language, "ProductCount" FROM "Languages" ORDER BY "ProductCount" DESC, "Name";

\echo ''
\echo '=== 5. Spot-check a few rows look right (price in major units, JSON path, enums=0) ==='
SELECT "Id", "Title", "Language", "Price", "PriceMinor", "Featured", "CategoryPath"
FROM "Books"
WHERE "Id" IN ('8301','8302','8078')
ORDER BY "Id";

\echo ''
\echo '=== 6. Editions per book (top 5 — Apprenticed/English 8078 should have 13) ==='
SELECT "BookId", COUNT(*) AS editions
FROM "Editions"
GROUP BY "BookId"
ORDER BY editions DESC
LIMIT 5;

\echo ''
\echo '=== 7. Data-integrity guards (all three should return 0 rows) ==='
\echo '-- 7a. duplicate slugs:'
SELECT "Slug", COUNT(*) FROM "Books" GROUP BY "Slug" HAVING COUNT(*) > 1;
\echo '-- 7b. books with an unknown category id:'
SELECT b."Id", b."CategoryId" FROM "Books" b
LEFT JOIN "Categories" c ON c."Id" = b."CategoryId"
WHERE c."Id" IS NULL;
\echo '-- 7c. orphan editions (BookId not in Books):'
SELECT e."Id", e."BookId" FROM "Editions" e
LEFT JOIN "Books" b ON b."Id" = e."BookId"
WHERE b."Id" IS NULL;
