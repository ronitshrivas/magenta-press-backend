using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data.Configurations;

public class ContentPageConfig : IEntityTypeConfiguration<ContentPage>
{
    public void Configure(EntityTypeBuilder<ContentPage> e)
    {
        e.ToTable("ContentPages");
        e.HasKey(p => p.Slug);
        e.Property(p => p.Slug).HasMaxLength(200);
    }
}

public class CmsSettingsConfig : IEntityTypeConfiguration<CmsSettings>
{
    public void Configure(EntityTypeBuilder<CmsSettings> e)
    {
        e.ToTable("CmsSettings");
        e.HasKey(s => s.Id);
        e.Property(s => s.FeaturedProductIds).HasJsonListConversion();
    }
}

public class ShippingSettingsConfig : IEntityTypeConfiguration<ShippingSettings>
{
    public void Configure(EntityTypeBuilder<ShippingSettings> e)
    {
        e.ToTable("ShippingSettings");
        e.HasKey(s => s.Id);
        e.Property(s => s.ServiceablePincodes).HasJsonListConversion();
    }
}

public class EnquiryConfig : IEntityTypeConfiguration<Enquiry>
{
    public void Configure(EntityTypeBuilder<Enquiry> e)
    {
        e.ToTable("Enquiries");
        e.HasKey(q => q.Id);
        e.HasIndex(q => q.Status);
        e.HasIndex(q => q.CreatedAt);
    }
}

public class AuditLogConfig : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> e)
    {
        e.ToTable("AuditLogs");
        e.HasKey(a => a.Id);
        e.HasIndex(a => a.CreatedAt);
        e.HasIndex(a => a.Actor);
    }
}

public class RefreshTokenConfig : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> e)
    {
        e.ToTable("RefreshTokens");
        e.HasKey(t => t.Id);
        e.HasOne(t => t.User).WithMany(u => u.RefreshTokens).HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(t => t.TokenHash);
    }
}
