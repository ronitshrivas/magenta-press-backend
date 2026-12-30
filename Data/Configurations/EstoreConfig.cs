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
