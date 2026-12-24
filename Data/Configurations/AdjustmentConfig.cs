using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data.Configurations;

public class OrderAdjustmentConfig : IEntityTypeConfiguration<OrderAdjustment>
{
    public void Configure(EntityTypeBuilder<OrderAdjustment> e)
    {
        e.ToTable("OrderAdjustments");
        e.HasKey(a => a.Id);
        e.Property(a => a.Id).HasMaxLength(64);
        e.Property(a => a.Currency).HasMaxLength(3).IsRequired();
        e.Property(a => a.Reason).HasMaxLength(500);
        e.Property(a => a.AdminRemarks).HasMaxLength(2000);
        e.Property(a => a.PaymentToken).HasMaxLength(128);
        e.Property(a => a.CreatedBy).HasMaxLength(200);

        e.HasOne(a => a.Order).WithMany(o => o.Adjustments)
            .HasForeignKey(a => a.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(a => a.OrderId);
        e.HasIndex(a => a.Status);
        // The payment token is how an unauthenticated secure link finds its adjustment, so it is
        // looked up frequently and must be unique.
        e.HasIndex(a => a.PaymentToken).IsUnique();
    }
}

public class OrderPaymentConfig : IEntityTypeConfiguration<OrderPayment>
{
    public void Configure(EntityTypeBuilder<OrderPayment> e)
    {
        e.ToTable("OrderPayments");
        e.HasKey(p => p.Id);
        e.Property(p => p.Id).HasMaxLength(64);
        e.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        e.Property(p => p.Provider).HasMaxLength(40);
        e.Property(p => p.ProviderRef).HasMaxLength(200);
        e.Property(p => p.AdjustmentId).HasMaxLength(64);

        e.HasOne(p => p.Order).WithMany(o => o.Payments)
            .HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade);
        // An adjustment may have a settling payment; keep the FK but don't cascade from it so a
        // payment row survives independently as part of the ledger.
        e.HasOne(p => p.Adjustment).WithMany()
            .HasForeignKey(p => p.AdjustmentId).OnDelete(DeleteBehavior.NoAction);

        e.HasIndex(p => p.OrderId);
        e.HasIndex(p => p.AdjustmentId);
        // The webhook matches a captured payment back to the right pending row by provider ref.
        e.HasIndex(p => new { p.Provider, p.ProviderRef });
    }
}

public class OrderRefundConfig : IEntityTypeConfiguration<OrderRefund>
{
    public void Configure(EntityTypeBuilder<OrderRefund> e)
    {
        e.ToTable("OrderRefunds");
        e.HasKey(r => r.Id);
        e.Property(r => r.Id).HasMaxLength(64);
        e.Property(r => r.Currency).HasMaxLength(3).IsRequired();
        e.Property(r => r.Reason).HasMaxLength(500);
        e.Property(r => r.Provider).HasMaxLength(40);
        e.Property(r => r.ProviderRef).HasMaxLength(200);
        e.Property(r => r.AdjustmentId).HasMaxLength(64);
        e.Property(r => r.CreatedBy).HasMaxLength(200);

        e.HasOne(r => r.Order).WithMany(o => o.Refunds)
            .HasForeignKey(r => r.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(r => r.OrderId);
        e.HasIndex(r => r.AdjustmentId);
    }
}
