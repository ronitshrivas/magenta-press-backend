using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data.Configurations;

public class EstoreProductConfig : IEntityTypeConfiguration<EstoreProduct>
{
    public void Configure(EntityTypeBuilder<EstoreProduct> e)
    {
        e.ToTable("EstoreProducts");
        e.HasKey(p => p.Id);
        e.Property(p => p.Id).HasMaxLength(100);
        e.Property(p => p.Slug).HasMaxLength(300).IsRequired();
        e.HasIndex(p => p.Slug).IsUnique();
        e.Property(p => p.Name).HasMaxLength(300).IsRequired();
        e.Property(p => p.Price).HasPrecision(12, 2);
        e.Property(p => p.Mrp).HasPrecision(12, 2);
        e.Property(p => p.PriceUsd).HasPrecision(12, 2);

        e.HasIndex(p => p.Status);
        e.HasIndex(p => p.CategoryId);
        e.HasIndex(p => p.Featured);

        e.Property(p => p.CategoryPath).HasJsonListConversion();
        e.Property(p => p.Images).HasJsonListConversion();
    }
}

public class EstoreCartItemConfig : IEntityTypeConfiguration<EstoreCartItem>
{
    public void Configure(EntityTypeBuilder<EstoreCartItem> e)
    {
        e.ToTable("EstoreCartItems");
        e.HasKey(c => c.Id);
        e.HasIndex(c => new { c.UserId, c.ProductId }).IsUnique(); // one row per product per user
        e.HasOne(c => c.Product).WithMany().HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class EstoreOrderConfig : IEntityTypeConfiguration<EstoreOrder>
{
    public void Configure(EntityTypeBuilder<EstoreOrder> e)
    {
        e.ToTable("EstoreOrders");
        e.HasKey(o => o.Id);
        e.Property(o => o.Id).HasMaxLength(100);
        e.HasIndex(o => o.UserId);
        e.HasIndex(o => o.Status);
        e.OwnsOne(o => o.Address);
        e.HasMany(o => o.Items).WithOne(i => i.Order!).HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasMany(o => o.StatusHistory).WithOne(h => h.Order!).HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class EstoreOrderItemConfig : IEntityTypeConfiguration<EstoreOrderItem>
{
    public void Configure(EntityTypeBuilder<EstoreOrderItem> e)
    {
        e.ToTable("EstoreOrderItems");
        e.HasKey(i => i.Id);
        e.HasIndex(i => i.OrderId);
    }
}

public class EstoreOrderStatusHistoryConfig : IEntityTypeConfiguration<EstoreOrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<EstoreOrderStatusHistory> e)
    {
        e.ToTable("EstoreOrderStatusHistory");
        e.HasKey(h => h.Id);
        e.HasIndex(h => h.OrderId);
    }
}
