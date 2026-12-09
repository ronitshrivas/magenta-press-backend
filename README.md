# MagentaPress Backend API (.NET 8 / ASP.NET Core)

A complete REST backend for the MagentaPress storefront: **authentication, catalogue (books),
e-commerce (cart, wishlist, addresses, checkout, orders, digital downloads) and an admin
console** (products, inventory, orders, customers/roles, content/CMS, settings, enquiries,
audit). Built with ASP.NET Core 8, Entity Framework Core and JWT auth. It mirrors the domain
model and server-authoritative rules of the existing Next.js storefront.

> Note: this project was scaffolded on Windows (Visual Studio). The code is cross-platform and
> runs anywhere the .NET 8 SDK is installed (Windows, macOS, Linux).

## Prerequisites

- **.NET 8 SDK** — https://dotnet.microsoft.com/download/dotnet/8.0
  - macOS: `brew install dotnet-sdk` (or the official installer)
  - Verify: `dotnet --version` (should print 8.x)
- For production SQL Server: a reachable SQL Server instance. For local dev, **SQLite** is the
  default and needs nothing installed.

## Quick start (local, SQLite, zero setup)

From the `magenta-press` project folder:

```bash
dotnet restore
dotnet run
```

On first run the app creates the SQLite database (`magentapress.db`), seeds the catalogue and
creates a super-admin, then starts. Open the API docs at:

- https://localhost:7258/swagger  (or http://localhost:5254/swagger)
- Health check: `GET /health`

### Default seeded admin (development)

- Email: `admin@magentapress.local`
- Password: `ChangeMe!2026`

Change these via the `Seed` section in `appsettings.Development.json`, or environment variables.
**Change the password before any shared/production use.**

## Configuration

All settings live in `appsettings.json` (overridden by `appsettings.Development.json` and
environment variables). Key sections:

- `Database:Provider` — `"Sqlite"` (default) or `"SqlServer"`.
- `ConnectionStrings:Sqlite` / `ConnectionStrings:SqlServer`.
- `Jwt:SigningKey` — **required**. A dev value is set in `appsettings.Development.json`. For
  production, set it via a secret, never in a committed file:
  ```bash
  dotnet user-secrets init
  dotnet user-secrets set "Jwt:SigningKey" "<a long random string, 32+ bytes>"
  ```
  or the environment variable `Jwt__SigningKey`.
- `Payments:Provider` — `"disabled"` (no payment collected) or `"test"` (checkout succeeds
  immediately, for local workflow review). A real gateway implements `IPaymentProvider`.
- `Store` — shipping rates, free-shipping threshold, serviceable pincodes, delivery estimate.
- `Seed` — initial admin + optional paths to import the real 72-book catalogue (see below).
- `Cors:AllowedOrigins` — defaults to `http://localhost:3000` (the Next.js storefront).

## Importing the real 72-book catalogue

The storefront keeps its verified catalogue as JSON in `research/data/`. To import it instead of
the small sample, set absolute paths in the `Seed` section (then delete `magentapress.db` so the
seeder runs again):

```json
"Seed": {
  "CatalogueJsonPath":  "/absolute/path/to/ronitshrivastav--magenta-press/research/data/products.json",
  "CategoriesJsonPath": "/absolute/path/to/ronitshrivastav--magenta-press/research/data/categories.json"
}
```

## Using real EF Core migrations (recommended for production)

The app runs out-of-the-box using `EnsureCreated()` when no migrations exist. For real
deployments, generate migrations so the schema is versioned:

```bash
dotnet tool install --global dotnet-ef        # once
dotnet ef migrations add InitialCreate
dotnet ef database update
```

Once a migration exists, startup automatically switches to `Migrate()`.

To target SQL Server, set `Database:Provider` to `SqlServer`, set the connection string, then
generate the migration against that provider.

## Switching to SQL Server

```json
"Database": { "Provider": "SqlServer" },
"ConnectionStrings": {
  "SqlServer": "Server=localhost;Database=MagentaPress;Trusted_Connection=True;TrustServerCertificate=True;"
}
```

## Project layout

```
Domain/          Entities and enums (the data model, wire-compatible with the storefront)
Data/            EF Core DbContext + fluent configurations
Dtos/            Request/response shapes per module
Services/        Business logic (auth, catalogue, cart, orders, downloads, admin, payments)
Controllers/     HTTP endpoints
Infrastructure/  Cross-cutting: JWT, authorization policies, commerce rules, audit, errors
Seed/            Idempotent database seeder + catalogue importer
Program.cs       Composition root (DI, auth, EF, Swagger, migrate+seed)
```

## API surface (high level)

Auth — `POST /api/auth/register|login|refresh|logout`, `GET/PATCH /api/auth/me`, `POST /api/auth/change-password`

Catalogue (public) — `GET /api/books` (search/filter/sort/paginate), `GET /api/books/{slug}`,
`GET /api/books/featured`, `GET /api/categories`, `GET /api/languages`

Content (public) — `GET /api/content/pages`, `GET /api/content/pages/{slug}`, `GET /api/content/home`,
`POST /api/enquiries`

Account / e-commerce (auth required) — `GET/POST/PATCH/DELETE /api/cart...`,
`GET/POST/DELETE /api/wishlist...`, `CRUD /api/account/addresses`,
`GET /api/checkout/quote`, `POST /api/checkout`, `GET /api/orders`, `GET /api/orders/{id}`,
`POST /api/orders/{id}/cancel|return`, `GET /api/account/library`,
`POST /api/downloads/{orderId}/{bookId}`, `GET /api/downloads/ticket/{ticketId}`

Admin (capability-gated) — `/api/admin/dashboard`, `/api/admin/products...` + `/inventory`,
`/api/admin/orders...`, `/api/admin/categories...`, `/api/admin/content...`,
`/api/admin/settings/cms|shipping`, `/api/admin/customers`, `/api/admin/roles`,
`/api/admin/enquiries...`, `/api/admin/audit`

## Security model

- JWT bearer access tokens (short-lived) + rotating opaque refresh tokens (hashed at rest).
- Admin roles (`super_admin`, `admin`, `product_manager`, `order_manager`, `content_manager`)
  map to capabilities (`products`, `orders`, `content`, `customers`, `settings`, `roles`);
  each admin endpoint requires a specific capability.
- Server-authoritative pricing: cart/checkout always resolve prices from the catalogue, never
  from the client. Order totals, shipping and stock are decided server-side in a transaction.
- Digital downloads use single-use tickets that expire (default 60s) and verify ownership,
  payment success and that the product is non-physical.
- All privileged actions are written to an append-only audit log.
