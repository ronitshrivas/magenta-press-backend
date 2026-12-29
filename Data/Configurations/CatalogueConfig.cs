using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data.Configurations;

// Shared helper: a value comparer so EF tracks changes to List<string> columns correctly.
internal static class JsonListComparer
{
    public static readonly ValueComparer<List<string>> Instance = new(
        (a, b) => (a ?? new()).SequenceEqual(b ?? new()),
        v => (v ?? new()).Aggregate(0, (acc, s) => HashCode.Combine(acc, s.GetHashCode())),
        v => (v ?? new()).ToList());
}

public class BookConfig : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> e)
    {
        e.ToTable("Books");
        e.HasKey(b => b.Id);
        e.Property(b => b.Id).HasMaxLength(100);
        e.Property(b => b.Slug).HasMaxLength(300).IsRequired();
        e.HasIndex(b => b.Slug).IsUnique();
        e.Property(b => b.Title).HasMaxLength(300).IsRequired();
        e.Property(b => b.Price).HasPrecision(12, 2);
        e.Property(b => b.Mrp).HasPrecision(12, 2);
        e.Property(b => b.PriceUsd).HasPrecision(12, 2);

        e.HasIndex(b => b.Status);
        e.HasIndex(b => b.Language);
        e.HasIndex(b => b.CategoryId);
        e.HasIndex(b => b.Featured);

        // List<string> columns stored as JSON text.
        e.Property(b => b.CategoryPath).HasJsonListConversion();
        e.Property(b => b.SourceImages).HasJsonListConversion();
        e.Property(b => b.Images).HasJsonListConversion();

        e.HasOne(b => b.Category)
            .WithMany(c => c.Books)
            .HasForeignKey(b => b.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        e.HasMany(b => b.Editions)
            .WithOne(ed => ed.Book!)
            .HasForeignKey(ed => ed.BookId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class EditionConfig : IEntityTypeConfiguration<Edition>
{
    public void Configure(EntityTypeBuilder<Edition> e)
    {
        e.ToTable("Editions");
        e.HasKey(x => x.Id);
        e.Property(x => x.Slug).HasMaxLength(300);
    }
}

public class CategoryConfig : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> e)
    {
        e.ToTable("Categories");
        e.HasKey(c => c.Id);
        e.Property(c => c.Id).HasMaxLength(100);
        e.Property(c => c.Slug).HasMaxLength(150);
        e.HasIndex(c => c.Slug).IsUnique();
    }
}

public class LanguageConfig : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> e)
    {
        e.ToTable("Languages");
        e.HasKey(l => l.Id);
        e.Property(l => l.Name).HasMaxLength(80).IsRequired();
        e.HasIndex(l => l.Name).IsUnique();
    }
}

public class SeriesConfig : IEntityTypeConfiguration<Series>
{
    public void Configure(EntityTypeBuilder<Series> e)
    {
        e.ToTable("Series");
        e.HasKey(x => x.Id);
        e.Property(x => x.Name).HasMaxLength(120).IsRequired();
        e.Property(x => x.Code).HasMaxLength(40);
        e.HasIndex(x => x.Name).IsUnique();
    }
}
