using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Seed;
using MagentaPress.Services;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ----------------------------------------------------------------------------
// Options binding
// ----------------------------------------------------------------------------
builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.SectionName));
builder.Services.Configure<StoreSettingsOptions>(config.GetSection(StoreSettingsOptions.SectionName));
builder.Services.Configure<PaymentOptions>(config.GetSection(PaymentOptions.SectionName));
builder.Services.Configure<DownloadOptions>(config.GetSection(DownloadOptions.SectionName));
builder.Services.Configure<SeedOptions>(config.GetSection(SeedOptions.SectionName));
builder.Services.Configure<MagentaPress.Infrastructure.Email.EmailOptions>(config.GetSection(MagentaPress.Infrastructure.Email.EmailOptions.SectionName));
builder.Services.Configure<AdjustmentOptions>(config.GetSection(AdjustmentOptions.SectionName));
builder.Services.Configure<AuthEmailOptions>(config.GetSection(AuthEmailOptions.SectionName));
builder.Services.Configure<GoogleAuthOptions>(config.GetSection(GoogleAuthOptions.SectionName));
builder.Services.Configure<CcavenueOptions>(config.GetSection(CcavenueOptions.SectionName));
builder.Services.Configure<MagentaPress.Infrastructure.Email.EmailBrandingOptions>(config.GetSection(MagentaPress.Infrastructure.Email.EmailBrandingOptions.SectionName));

// ----------------------------------------------------------------------------
// Database. Provider is chosen by config, but a DATABASE_URL environment variable
// (set by docker-compose / Railway as postgres://user:pass@host:port/db) always wins
// and selects PostgreSQL — this is how the production container connects to Postgres.
//   DATABASE_URL present            -> PostgreSQL (production)
//   Database:Provider = "Postgres"  -> PostgreSQL (ConnectionStrings:Postgres)
//   Database:Provider = "SqlServer" -> SQL Server
//   otherwise                       -> SQLite (zero-setup local dev)
// ----------------------------------------------------------------------------
var databaseUrl = config["DATABASE_URL"] ?? Environment.GetEnvironmentVariable("DATABASE_URL");
var provider = config["Database:Provider"] ?? "Sqlite";
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (!string.IsNullOrWhiteSpace(databaseUrl))
        options.UseNpgsql(NpgsqlConnectionStringFrom(databaseUrl));
    else if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(config.GetConnectionString("Postgres"));
    else if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        options.UseSqlServer(config.GetConnectionString("SqlServer"));
    else
        options.UseSqlite(config.GetConnectionString("Sqlite"));
});

// Convert a URL-style DATABASE_URL (postgres://user:pass@host:port/db?params) into an
// Npgsql key/value connection string. Returned unchanged if it is already key/value form.
static string NpgsqlConnectionStringFrom(string value)
{
    if (!value.Contains("://")) return value; // already a key/value connection string
    var uri = new Uri(value);
    var userInfo = uri.UserInfo.Split(':', 2);
    var builder = new Npgsql.NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = uri.AbsolutePath.TrimStart('/'),
        Username = Uri.UnescapeDataString(userInfo.ElementAtOrDefault(0) ?? ""),
        Password = Uri.UnescapeDataString(userInfo.ElementAtOrDefault(1) ?? "")
    };
    // Honor sslmode when supplied (e.g. managed Postgres); default otherwise.
    var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(kv => kv.Split('=', 2))
        .Where(kv => kv.Length == 2)
        .ToDictionary(kv => kv[0], kv => Uri.UnescapeDataString(kv[1]), StringComparer.OrdinalIgnoreCase);
    if (query.TryGetValue("sslmode", out var sslmode) &&
        Enum.TryParse<Npgsql.SslMode>(sslmode, true, out var mode))
        builder.SslMode = mode;
    return builder.ConnectionString;
}

// ----------------------------------------------------------------------------
// Identity (password hashing, user store). No cookie UI — this is a token API.
// ----------------------------------------------------------------------------
builder.Services.AddIdentityCore<AppUser>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

// ----------------------------------------------------------------------------
// JWT authentication
// ----------------------------------------------------------------------------
var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey))
    throw new InvalidOperationException(
        "Jwt:SigningKey is not configured. Set it via user-secrets or the Jwt__SigningKey environment variable.");

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

// ----------------------------------------------------------------------------
// Authorization: one policy per admin capability, backed by CapabilityHandler.
// ----------------------------------------------------------------------------
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, CapabilityHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.Products,  p => p.Requirements.Add(new CapabilityRequirement(AdminPrivileges.Products)));
    options.AddPolicy(Policies.Orders,    p => p.Requirements.Add(new CapabilityRequirement(AdminPrivileges.Orders)));
    options.AddPolicy(Policies.Content,   p => p.Requirements.Add(new CapabilityRequirement(AdminPrivileges.Content)));
    options.AddPolicy(Policies.Customers, p => p.Requirements.Add(new CapabilityRequirement(AdminPrivileges.Customers)));
    options.AddPolicy(Policies.Settings,  p => p.Requirements.Add(new CapabilityRequirement(AdminPrivileges.Settings)));
    options.AddPolicy(Policies.Roles,     p => p.Requirements.Add(new CapabilityRequirement(AdminPrivileges.Roles)));
});

// ----------------------------------------------------------------------------
// CORS (allow the Next.js storefront origin)
// ----------------------------------------------------------------------------
var corsOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new[] { "http://localhost:3000" };
builder.Services.AddCors(options => options.AddDefaultPolicy(p =>
    p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

// ----------------------------------------------------------------------------
// MVC + JSON (serialize enums as their string wire values via the converters on each enum)
// ----------------------------------------------------------------------------
builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "MagentaPress API", Version = "v1",
        Description = "Backend API for the MagentaPress storefront: authentication, catalogue, e-commerce and admin." });

    // Add a Bearer auth button in Swagger UI.
    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization", Type = SecuritySchemeType.Http, Scheme = "bearer",
        BearerFormat = "JWT", In = ParameterLocation.Header,
        Description = "Paste the access token (without the 'Bearer ' prefix).",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    c.AddSecurityDefinition("Bearer", scheme);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });
});

// ----------------------------------------------------------------------------
// Application services (DI)
// ----------------------------------------------------------------------------
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<IAuditService, AuditService>();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddScoped<ICatalogueService, CatalogueService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IDownloadService, DownloadService>();
builder.Services.AddScoped<IEnquiryService, EnquiryService>();
builder.Services.AddScoped<IVisitorService, VisitorService>();
builder.Services.AddScoped<IUploadService, UploadService>();
builder.Services.AddScoped<IAdminProductService, AdminProductService>();
// eStore services (separate catalogue + admin product management; shares auth/db).
builder.Services.AddScoped<IEstoreCatalogueService, EstoreCatalogueService>();
builder.Services.AddScoped<IEstoreAdminProductService, EstoreAdminProductService>();
builder.Services.AddScoped<IEstoreCartService, EstoreCartService>();
builder.Services.AddScoped<IEstoreOrderService, EstoreOrderService>();
builder.Services.AddScoped<IEstoreAdminOrderService, EstoreAdminOrderService>();
builder.Services.AddScoped<IAdminOrderService, AdminOrderService>();
builder.Services.AddScoped<IAdjustmentService, AdjustmentService>();
builder.Services.AddScoped<IAdminService, AdminService>();

// HttpClient factory (used by the Razorpay provider to call the gateway REST API).
builder.Services.AddHttpClient();

// CCAvenue crypto/helper service — always registered because PaymentWebhookService depends on it
// to decrypt callbacks; it only does real work when CCAvenue is the active provider.
builder.Services.AddScoped<ICcavenueService, CcavenueService>();
builder.Services.AddSingleton<IExchangeRateService, ExchangeRateService>();

// Payment provider is selected by the "Payments:Provider" setting:
//   "razorpay"  -> real gateway (async; confirmed by webhook)
//   "ccavenue"  -> CCAvenue redirect gateway (confirmed by the ccavenue/callback endpoint)
//   "test"/"disabled" -> StubPaymentProvider (local workflow review)
var paymentProvider = config.GetValue<string>("Payments:Provider") ?? "disabled";
if (string.Equals(paymentProvider, "razorpay", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddScoped<IPaymentProvider, RazorpayPaymentProvider>();
else if (string.Equals(paymentProvider, "ccavenue", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddScoped<IPaymentProvider, CcavenuePaymentProvider>();
else
    builder.Services.AddScoped<IPaymentProvider, StubPaymentProvider>();

builder.Services.AddScoped<IPaymentWebhookService, PaymentWebhookService>();
builder.Services.AddScoped<DatabaseSeeder>();

// News/blog, newsletter, email, and product engagement.
builder.Services.AddScoped<INewsService, NewsService>();
builder.Services.AddScoped<INewsletterService, NewsletterService>();
builder.Services.AddScoped<IEngagementService, EngagementService>();
builder.Services.AddScoped<IShippingZoneService, ShippingZoneService>();
builder.Services.AddScoped<MagentaPress.Infrastructure.Email.IEmailSender, MagentaPress.Infrastructure.Email.SmtpEmailSender>();
builder.Services.AddSingleton<MagentaPress.Infrastructure.Email.IEmailTemplateStore, MagentaPress.Infrastructure.Email.EmailTemplateStore>();
builder.Services.AddSingleton<MagentaPress.Infrastructure.Email.INewsletterNotifier, MagentaPress.Infrastructure.Email.NewsletterNotifier>();

var app = builder.Build();

// Wire the static EmailTemplates facade to the DI-resolved template store + branding options,
// so the kit HTML templates render with the configured asset host, links and support address.
MagentaPress.Infrastructure.Email.EmailTemplates.Store =
    app.Services.GetRequiredService<MagentaPress.Infrastructure.Email.IEmailTemplateStore>();
MagentaPress.Infrastructure.Email.EmailTemplates.Branding =
    app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<MagentaPress.Infrastructure.Email.EmailBrandingOptions>>().Value;

// ----------------------------------------------------------------------------
// Migrate + seed at startup.
// ----------------------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // Apply EF Core migrations when they exist; otherwise create the schema directly so the
    // API runs out-of-the-box before any migration has been generated. For production, generate
    // migrations (see README) and this will use them automatically.
    if ((await db.Database.GetPendingMigrationsAsync()).Any() ||
        (await db.Database.GetAppliedMigrationsAsync()).Any())
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }

    var seedEnabled = config.GetValue("Seed:Enabled", true);
    if (seedEnabled)
    {
        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.RunAsync();
    }
}

// ----------------------------------------------------------------------------
// HTTP pipeline
// ----------------------------------------------------------------------------
app.UseMiddleware<ExceptionMiddleware>();

// Honor the reverse proxy's forwarded headers (scheme, host, and the /mp path prefix)
// so generated URLs and Swagger work correctly behind nginx.
var forwardedOptions = new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                     | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
                     | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedHost
};
forwardedOptions.KnownNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

// Apply the X-Forwarded-Prefix (e.g. "/mp") to the request path base so Swagger and
// generated links resolve under the proxy sub-path.
app.Use((context, next) =>
{
    var prefix = context.Request.Headers["X-Forwarded-Prefix"].FirstOrDefault();
    if (!string.IsNullOrEmpty(prefix))
        context.Request.PathBase = prefix;
    return next();
});

// Swagger is enabled in all environments. UseSwagger rewrites the OpenAPI "servers" URL
// using the forwarded PathBase (e.g. /mp) so the spec and the UI agree behind the proxy.
app.UseSwagger(c =>
{
    c.PreSerializeFilters.Add((swaggerDoc, httpReq) =>
    {
        var basePath = httpReq.PathBase.HasValue ? httpReq.PathBase.Value : string.Empty;
        swaggerDoc.Servers = new List<Microsoft.OpenApi.Models.OpenApiServer>
        {
            new() { Url = $"{httpReq.Scheme}://{httpReq.Host.Value}{basePath}" }
        };
    });
});
app.UseSwaggerUI(c =>
{
    // Relative to the UI page itself (/swagger/ or /mp/swagger/), so the spec always
    // resolves under the same prefix the UI was served from.
    c.SwaggerEndpoint("./v1/swagger.json", "MagentaPress API v1");
    c.RoutePrefix = "swagger";
});

// Only redirect to HTTPS in development; in the container TLS is terminated by nginx.
if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseCors();

// Serve uploaded images from the uploads folder at the public path "/uploads".
var uploadsPath = builder.Configuration["Uploads:Path"];
if (string.IsNullOrWhiteSpace(uploadsPath))
    uploadsPath = System.IO.Path.Combine(app.Environment.ContentRootPath, "uploads");
System.IO.Directory.CreateDirectory(uploadsPath);
app.UseStaticFiles(new Microsoft.AspNetCore.Builder.StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads"
});

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Simple liveness probe.
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "magentapress-api" }));

app.Run();