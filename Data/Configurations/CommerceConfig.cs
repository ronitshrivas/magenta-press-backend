using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data.Configurations;

public class AddressConfig : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> e)
    {
        e.ToTable("Addresses");
        e.HasKey(a => a.Id);
        e.HasOne(a => a.User).WithMany(u => u.Addresses).HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(a => a.UserId);
    }
}

public class CartItemConfig : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> e)
    {
        e.ToTable("CartItems");
        e.HasKey(c => c.Id);
        e.HasOne(c => c.User).WithMany(u => u.CartItems).HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(c => c.Book).WithMany().HasForeignKey(c => c.BookId).OnDelete(DeleteBehavior.Cascade);
        // One row per (user, book); quantity accumulates.
        e.HasIndex(c => new { c.UserId, c.BookId }).IsUnique();
    }
}

public class WishlistItemConfig : IEntityTypeConfiguration<WishlistItem>
{
    public void Configure(EntityTypeBuilder<WishlistItem> e)
    {
        e.ToTable("WishlistItems");
        e.HasKey(w => w.Id);
        e.HasOne(w => w.User).WithMany(u => u.WishlistItems).HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(w => w.Book).WithMany().HasForeignKey(w => w.BookId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(w => new { w.UserId, w.BookId }).IsUnique();
    }
}

public class OrderConfig : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> e)
    {
        e.ToTable("Orders");
        e.HasKey(o => o.Id);
        e.HasOne(o => o.User).WithMany(u => u.Orders).HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(o => o.UserId);
        e.HasIndex(o => o.Status);
        e.HasIndex(o => o.CreatedAt);

        // Snapshotted shipping address as an owned type (columns on the Orders table).
        e.OwnsOne(o => o.Address);

        e.HasMany(o => o.Items).WithOne(i => i.Order!).HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasMany(o => o.StatusHistory).WithOne(h => h.Order!).HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class OrderItemConfig : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> e)
    {
        e.ToTable("OrderItems");
        e.HasKey(i => i.Id);
        e.HasIndex(i => i.OrderId);
    }
}

public class OrderStatusHistoryConfig : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> e)
    {
        e.ToTable("OrderStatusHistory");
        e.HasKey(h => h.Id);
        e.HasIndex(h => h.OrderId);
    }
}

public class DownloadTicketConfig : IEntityTypeConfiguration<DownloadTicket>
{
    public void Configure(EntityTypeBuilder<DownloadTicket> e)
    {
        e.ToTable("DownloadTickets");
        e.HasKey(t => t.Id);
        e.Property(t => t.Id).HasMaxLength(64);
        e.HasIndex(t => t.UserId);
    }
}

public class InventoryLogConfig : IEntityTypeConfiguration<InventoryLog>
{
    public void Configure(EntityTypeBuilder<InventoryLog> e)
    {
        e.ToTable("InventoryLogs");
        e.HasKey(l => l.Id);
        e.HasIndex(l => l.BookId);
        e.HasIndex(l => l.OrderId);
    }
}

public class PaymentEventConfig : IEntityTypeConfiguration<PaymentEvent>
{
    public void Configure(EntityTypeBuilder<PaymentEvent> e)
    {
        e.ToTable("PaymentEvents");
        e.HasKey(p => p.Id);
        e.Property(p => p.Provider).HasMaxLength(40).IsRequired();
        e.Property(p => p.EventId).HasMaxLength(200).IsRequired();
        e.Property(p => p.EventType).HasMaxLength(100);
        // De-duplicate webhook deliveries by (provider, event id).
        e.HasIndex(p => new { p.Provider, p.EventId }).IsUnique();
        e.HasIndex(p => p.OrderId);
    }
}
