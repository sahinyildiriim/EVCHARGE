using EVCharge.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EVCharge.Infrastructure.Data.Configurations;

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> user)
    {
        user.Property(u => u.FullName).HasMaxLength(100).IsRequired();
        user.Property(u => u.PhoneNumber).HasMaxLength(20);

        // Identity checks e-mails are unique in code; the index also stops two sign-ups racing.
        user.HasIndex(u => u.NormalizedEmail).IsUnique();

        // A manager leaves the operator when it is deleted, but keeps the account.
        user.HasOne(u => u.Operator)
            .WithMany(o => o.Managers)
            .HasForeignKey(u => u.OperatorId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class OperatorConfiguration : IEntityTypeConfiguration<Operator>
{
    public void Configure(EntityTypeBuilder<Operator> op)
    {
        op.Property(o => o.Name).HasMaxLength(150).IsRequired();
        op.Property(o => o.TaxNumber).HasMaxLength(11).IsRequired();
        op.Property(o => o.ContactEmail).HasMaxLength(254).IsRequired();
        op.Property(o => o.ContactPhone).HasMaxLength(20);
        op.HasIndex(o => o.TaxNumber).IsUnique();
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> token)
    {
        token.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
        token.HasIndex(t => t.TokenHash).IsUnique();

        token.HasOne(t => t.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
