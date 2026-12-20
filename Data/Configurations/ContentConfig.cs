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

public class VisitConfig : IEntityTypeConfiguration<Visit>
{
    public void Configure(EntityTypeBuilder<Visit> e)
    {
        e.ToTable("Visits");
        e.HasKey(v => v.Id);
        e.Property(v => v.Path).HasMaxLength(2048);
        e.Property(v => v.Referrer).HasMaxLength(2048);
        e.Property(v => v.UserAgent).HasMaxLength(1024);
        e.Property(v => v.SessionId).HasMaxLength(100);
        e.Property(v => v.VisitorHash).HasMaxLength(64);
        e.HasIndex(v => v.CreatedAt);
        e.HasIndex(v => v.VisitDate);
        e.HasIndex(v => v.Path);
        e.HasIndex(v => v.VisitorHash);
    }
}

public class ShippingZoneConfig : IEntityTypeConfiguration<ShippingZone>
{
    public void Configure(EntityTypeBuilder<ShippingZone> e)
    {
        e.ToTable("ShippingZones");
        e.HasKey(z => z.Id);
        e.Property(z => z.Name).HasMaxLength(120).IsRequired();
        e.Property(z => z.CountryCodes).HasJsonListConversion();
        e.Property(z => z.DeliveryEstimate).HasMaxLength(200);
        e.HasIndex(z => z.IsDefault);
    }
}
