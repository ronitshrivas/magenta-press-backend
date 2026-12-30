using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data;

/// <summary>
/// The EF Core database context. Inherits from IdentityDbContext so ASP.NET Core Identity's
/// user/role tables live alongside the domain tables. Entity shape (JSON columns, owned types,
/// keys, indexes) is configured in Data/Configurations/*.
/// </summary>
public class AppDbContext : IdentityDbContext<AppUser, IdentityRole, string>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Catalogue
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Edition> Editions => Set<Edition>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Series> SeriesList => Set<Series>();
    public DbSet<EstoreProduct> EstoreProducts => Set<EstoreProduct>();
    public DbSet<EstoreCartItem> EstoreCartItems => Set<EstoreCartItem>();
    public DbSet<EstoreOrder> EstoreOrders => Set<EstoreOrder>();
    public DbSet<EstoreOrderItem> EstoreOrderItems => Set<EstoreOrderItem>();
    public DbSet<EstoreOrderStatusHistory> EstoreOrderStatusHistory => Set<EstoreOrderStatusHistory>();

    // Commerce
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<DownloadTicket> DownloadTickets => Set<DownloadTicket>();
    public DbSet<InventoryLog> InventoryLogs => Set<InventoryLog>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();

    // International order adjustments and the post-checkout payment/refund ledger.
    public DbSet<OrderAdjustment> OrderAdjustments => Set<OrderAdjustment>();
    public DbSet<OrderPayment> OrderPayments => Set<OrderPayment>();
    public DbSet<OrderRefund> OrderRefunds => Set<OrderRefund>();

    // Content / CMS
    public DbSet<ContentPage> ContentPages => Set<ContentPage>();
    public DbSet<CmsSettings> CmsSettings => Set<CmsSettings>();
    public DbSet<ShippingSettings> ShippingSettings => Set<ShippingSettings>();
    public DbSet<Enquiry> Enquiries => Set<Enquiry>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();

    // News/blog, newsletter, and product engagement.
    public DbSet<NewsPost> NewsPosts => Set<NewsPost>();
    public DbSet<NewsletterSubscriber> NewsletterSubscribers => Set<NewsletterSubscriber>();
    public DbSet<ProductLike> ProductLikes => Set<ProductLike>();
    public DbSet<ProductComment> ProductComments => Set<ProductComment>();
    public DbSet<NewsLike> NewsLikes => Set<NewsLike>();
    public DbSet<NewsComment> NewsComments => Set<NewsComment>();
    public DbSet<ShippingZone> ShippingZones => Set<ShippingZone>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        // Apply every IEntityTypeConfiguration in this assembly.
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
