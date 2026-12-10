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

// Hosts like Railway provide the port via the PORT env var and terminate TLS at their
// edge. When PORT is set, listen on plain HTTP on all interfaces at that port.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// ----------------------------------------------------------------------------
// Options binding
// ----------------------------------------------------------------------------
builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.SectionName));
builder.Services.Configure<StoreSettingsOptions>(config.GetSection(StoreSettingsOptions.SectionName));
builder.Services.Configure<PaymentOptions>(config.GetSection(PaymentOptions.SectionName));
builder.Services.Configure<DownloadOptions>(config.GetSection(DownloadOptions.SectionName));
builder.Services.Configure<SeedOptions>(config.GetSection(SeedOptions.SectionName));

// ----------------------------------------------------------------------------
// Database (SQLite for local dev, SQL Server for production) chosen by config.
// ----------------------------------------------------------------------------
// Railway (and many PaaS hosts) inject a DATABASE_URL like
// "postgres://user:pass@host:port/dbname". When present, we use PostgreSQL automatically;
// otherwise the Database:Provider config value chooses SQLite (local dev) or SQL Server.
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
var provider = !string.IsNullOrWhiteSpace(databaseUrl)
    ? "Postgres"
    : (config["Database:Provider"] ?? "Sqlite");

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
    {
        // Prefer an explicit Npgsql connection string, then a DATABASE_URL, then config.
        var pg = config.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(pg) && !string.IsNullOrWhiteSpace(databaseUrl))
            pg = BuildNpgsqlConnectionString(databaseUrl);
        options.UseNpgsql(pg);
    }
    else if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(config.GetConnectionString("SqlServer"));
    }
    else
    {
        options.UseSqlite(config.GetConnectionString("Sqlite"));
    }
});

// Converts a "postgres://user:pass@host:port/db" URL into an Npgsql key/value connection string.
static string BuildNpgsqlConnectionString(string url)
{
    var uri = new Uri(url);
    var userInfo = uri.UserInfo.Split(':', 2);
    var builder = new Npgsql.NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
        Database = uri.AbsolutePath.TrimStart('/'),
        SslMode = Npgsql.SslMode.Prefer
    };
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
builder.Services.AddScoped<ICatalogueService, CatalogueService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IDownloadService, DownloadService>();
builder.Services.AddScoped<IEnquiryService, EnquiryService>();
builder.Services.AddScoped<IAdminProductService, AdminProductService>();
builder.Services.AddScoped<IAdminOrderService, AdminOrderService>();
builder.Services.AddScoped<IAdminService, AdminService>();

builder.Services.AddScoped<IPaymentProvider, StubPaymentProvider>();
builder.Services.AddScoped<DatabaseSeeder>();

var app = builder.Build();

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

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Simple liveness probe.
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "magentapress-api" }));

app.Run();
