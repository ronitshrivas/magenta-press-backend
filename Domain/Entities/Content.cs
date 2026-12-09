using MagentaPress.Domain.Enums;

namespace MagentaPress.Domain.Entities;

/// <summary>A CMS content page (About, Wholesale, etc.), addressed by slug.</summary>
public class ContentPage
{
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public ProductStatus Status { get; set; } = ProductStatus.Published;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Singleton homepage / CMS settings. Exactly one row (Id = 1).</summary>
public class CmsSettings
{
    public int Id { get; set; } = 1;
    public string Announcement { get; set; } = string.Empty;
    public string HeroEyebrow { get; set; } = string.Empty;
    public string HeroTitle { get; set; } = string.Empty;
    public string HeroBody { get; set; } = string.Empty;
    public List<string> FeaturedProductIds { get; set; } = new();
}

/// <summary>Singleton shipping settings. Exactly one row (Id = 1).</summary>
public class ShippingSettings
{
    public int Id { get; set; } = 1;
    public int BaseRateMinor { get; set; }
    public int? FreeShippingThresholdMinor { get; set; }
    public List<string> ServiceablePincodes { get; set; } = new();
    public string DeliveryEstimate { get; set; } = string.Empty;
    public bool PreviewAcceptAnySixDigitPin { get; set; } = true;
}

/// <summary>A customer enquiry submitted through the storefront contact form.</summary>
public class Enquiry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Topic { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public EnquiryStatus Status { get; set; } = EnquiryStatus.New;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>An append-only audit record of a privileged action.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public string Actor { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Entity { get; set; } = string.Empty;
    public string MetadataJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
