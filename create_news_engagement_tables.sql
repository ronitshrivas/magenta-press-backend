-- Creates tables for: news/blog posts, newsletter subscribers, product likes, product comments.
-- PostgreSQL. Idempotent (IF NOT EXISTS) so it is safe to run once on the live database and
-- harmless to re-run. Column types/casing match what EF Core expects for these entities.

-- ---------- NewsPosts ----------
CREATE TABLE IF NOT EXISTS "NewsPosts" (
    "Id"                  varchar(100)  PRIMARY KEY,
    "Slug"                varchar(300)  NOT NULL,
    "Title"               varchar(300)  NOT NULL,
    "Excerpt"             text          NOT NULL DEFAULT '',
    "Body"                text          NOT NULL DEFAULT '',
    "CoverImage"          varchar(2048) NOT NULL DEFAULT '',
    "Author"              text          NOT NULL DEFAULT '',
    "Tags"                text          NOT NULL DEFAULT '[]',
    "Status"              integer       NOT NULL DEFAULT 1,
    "PublishedAt"         timestamp with time zone NULL,
    "SubscribersNotified" boolean       NOT NULL DEFAULT false,
    "CreatedAt"           timestamp with time zone NOT NULL DEFAULT now(),
    "UpdatedAt"           timestamp with time zone NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_NewsPosts_Slug"        ON "NewsPosts" ("Slug");
CREATE INDEX        IF NOT EXISTS "IX_NewsPosts_Status"      ON "NewsPosts" ("Status");
CREATE INDEX        IF NOT EXISTS "IX_NewsPosts_PublishedAt" ON "NewsPosts" ("PublishedAt");

-- ---------- NewsletterSubscribers ----------
CREATE TABLE IF NOT EXISTS "NewsletterSubscribers" (
    "Id"               varchar(100) PRIMARY KEY,
    "Email"            varchar(320) NOT NULL,
    "IsActive"         boolean      NOT NULL DEFAULT true,
    "UnsubscribeToken" varchar(64)  NOT NULL DEFAULT '',
    "Source"           text         NOT NULL DEFAULT 'storefront',
    "CreatedAt"        timestamp with time zone NOT NULL DEFAULT now(),
    "UnsubscribedAt"   timestamp with time zone NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_NewsletterSubscribers_Email"            ON "NewsletterSubscribers" ("Email");
CREATE INDEX        IF NOT EXISTS "IX_NewsletterSubscribers_UnsubscribeToken" ON "NewsletterSubscribers" ("UnsubscribeToken");

-- ---------- ProductLikes ----------
CREATE TABLE IF NOT EXISTS "ProductLikes" (
    "Id"        bigserial PRIMARY KEY,
    "UserId"    text      NOT NULL DEFAULT '',
    "BookId"    varchar(100) NOT NULL DEFAULT '',
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT "FK_ProductLikes_Books_BookId" FOREIGN KEY ("BookId") REFERENCES "Books" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ProductLikes_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductLikes_UserId_BookId" ON "ProductLikes" ("UserId", "BookId");
CREATE INDEX        IF NOT EXISTS "IX_ProductLikes_BookId"        ON "ProductLikes" ("BookId");

-- ---------- ProductComments ----------
CREATE TABLE IF NOT EXISTS "ProductComments" (
    "Id"         bigserial PRIMARY KEY,
    "UserId"     text      NOT NULL DEFAULT '',
    "BookId"     varchar(100) NOT NULL DEFAULT '',
    "AuthorName" varchar(200) NOT NULL DEFAULT '',
    "Body"       varchar(4000) NOT NULL DEFAULT '',
    "IsHidden"   boolean   NOT NULL DEFAULT false,
    "CreatedAt"  timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT "FK_ProductComments_Books_BookId" FOREIGN KEY ("BookId") REFERENCES "Books" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ProductComments_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS "IX_ProductComments_BookId"    ON "ProductComments" ("BookId");
CREATE INDEX IF NOT EXISTS "IX_ProductComments_CreatedAt" ON "ProductComments" ("CreatedAt");
