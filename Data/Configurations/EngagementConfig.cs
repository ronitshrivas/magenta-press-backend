using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data.Configurations;

public class NewsPostConfig : IEntityTypeConfiguration<NewsPost>
{
    public void Configure(EntityTypeBuilder<NewsPost> e)
    {
        e.ToTable("NewsPosts");
        e.HasKey(p => p.Id);
        e.Property(p => p.Id).HasMaxLength(100);
        e.Property(p => p.Slug).HasMaxLength(300).IsRequired();
        e.HasIndex(p => p.Slug).IsUnique();
        e.Property(p => p.Title).HasMaxLength(300).IsRequired();
        e.Property(p => p.CoverImage).HasMaxLength(2048);
        e.Property(p => p.Tags).HasJsonListConversion();
        e.HasIndex(p => p.Status);
        e.HasIndex(p => p.PublishedAt);
    }
}

public class NewsletterSubscriberConfig : IEntityTypeConfiguration<NewsletterSubscriber>
{
    public void Configure(EntityTypeBuilder<NewsletterSubscriber> e)
    {
        e.ToTable("NewsletterSubscribers");
        e.HasKey(s => s.Id);
        e.Property(s => s.Email).HasMaxLength(320).IsRequired();
        e.HasIndex(s => s.Email).IsUnique();
        e.Property(s => s.UnsubscribeToken).HasMaxLength(64);
        e.HasIndex(s => s.UnsubscribeToken);
    }
}

public class ProductLikeConfig : IEntityTypeConfiguration<ProductLike>
{
    public void Configure(EntityTypeBuilder<ProductLike> e)
    {
        e.ToTable("ProductLikes");
        e.HasKey(l => l.Id);
        // One like per user per book.
        e.HasIndex(l => new { l.UserId, l.BookId }).IsUnique();
        e.HasIndex(l => l.BookId);
        e.HasOne(l => l.Book).WithMany().HasForeignKey(l => l.BookId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProductCommentConfig : IEntityTypeConfiguration<ProductComment>
{
    public void Configure(EntityTypeBuilder<ProductComment> e)
    {
        e.ToTable("ProductComments");
        e.HasKey(c => c.Id);
        e.Property(c => c.AuthorName).HasMaxLength(200);
        e.Property(c => c.Body).HasMaxLength(4000).IsRequired();
        e.HasIndex(c => c.BookId);
        e.HasIndex(c => c.CreatedAt);
        e.HasOne(c => c.Book).WithMany().HasForeignKey(c => c.BookId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NewsLikeConfig : IEntityTypeConfiguration<NewsLike>
{
    public void Configure(EntityTypeBuilder<NewsLike> e)
    {
        e.ToTable("NewsLikes");
        e.HasKey(l => l.Id);
        e.HasIndex(l => new { l.UserId, l.NewsId }).IsUnique(); // one like per user per post
        e.HasIndex(l => l.NewsId);
        e.HasOne(l => l.News).WithMany().HasForeignKey(l => l.NewsId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NewsCommentConfig : IEntityTypeConfiguration<NewsComment>
{
    public void Configure(EntityTypeBuilder<NewsComment> e)
    {
        e.ToTable("NewsComments");
        e.HasKey(c => c.Id);
        e.Property(c => c.AuthorName).HasMaxLength(200);
        e.Property(c => c.Body).HasMaxLength(4000).IsRequired();
        e.HasIndex(c => c.NewsId);
        e.HasIndex(c => c.CreatedAt);
        e.HasOne(c => c.News).WithMany().HasForeignKey(c => c.NewsId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
