using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Data.Configurations;

public class PasswordResetTokenConfig : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> e)
    {
        e.ToTable("PasswordResetTokens");
        e.HasKey(t => t.Id);
        e.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
        e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(t => t.TokenHash).IsUnique();
        e.HasIndex(t => t.UserId);
    }
}

public class OtpCodeConfig : IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<OtpCode> e)
    {
        e.ToTable("OtpCodes");
        e.HasKey(o => o.Id);
        e.Property(o => o.Email).HasMaxLength(256).IsRequired();
        e.Property(o => o.Purpose).HasMaxLength(40).IsRequired();
        e.Property(o => o.CodeHash).HasMaxLength(128).IsRequired();
        // Look-ups are by (email, purpose) for the most recent active code.
        e.HasIndex(o => new { o.Email, o.Purpose });
        e.HasIndex(o => o.ExpiresAt);
    }
}
