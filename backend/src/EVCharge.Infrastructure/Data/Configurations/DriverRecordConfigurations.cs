using EVCharge.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EVCharge.Infrastructure.Data.Configurations;

internal sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> campaign)
    {
        campaign.Property(c => c.Code).HasMaxLength(32).IsRequired();
        campaign.Property(c => c.Title).HasMaxLength(100).IsRequired();
        campaign.Property(c => c.Description).HasMaxLength(500);
        campaign.Property(c => c.MaxDiscountAmount).HasPrecision(10, 2);
        campaign.HasIndex(c => c.Code).IsUnique();
        campaign.ToTable(t =>
        {
            t.HasCheckConstraint("ck_campaigns_percent", "discount_percent BETWEEN 1 AND 100");
            // The quota is also enforced by the conditional update that uses it up.
            t.HasCheckConstraint("ck_campaigns_quota", "total_quota IS NULL OR used_count <= total_quota");
        });
    }
}

internal sealed class DriverCampaignConfiguration : IEntityTypeConfiguration<DriverCampaign>
{
    public void Configure(EntityTypeBuilder<DriverCampaign> added)
    {
        added.Property(d => d.DiscountAmount).HasPrecision(10, 2);
        // Once per driver per campaign.
        added.HasIndex(d => new { d.UserId, d.CampaignId }).IsUnique();
        added.HasOne<AppUser>().WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
        added.HasOne(d => d.Campaign).WithMany().HasForeignKey(d => d.CampaignId).OnDelete(DeleteBehavior.Restrict);
        added.HasOne<ChargingSession>().WithMany().HasForeignKey(d => d.SessionId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class RfidCardConfiguration : IEntityTypeConfiguration<RfidCard>
{
    public void Configure(EntityTypeBuilder<RfidCard> card)
    {
        card.Property(c => c.Name).HasMaxLength(40).IsRequired();
        card.Property(c => c.Uid).HasMaxLength(20).IsRequired();
        card.HasIndex(c => c.Uid).IsUnique();
        card.HasIndex(c => c.UserId);
        card.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SupportRequestConfiguration : IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> request)
    {
        request.Property(r => r.Message).HasMaxLength(2000).IsRequired();
        request.HasIndex(r => new { r.UserId, r.CreatedAt });
        request.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        request.HasOne<ChargingSession>().WithMany().HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.SetNull);
        request.HasOne<Appointment>().WithMany().HasForeignKey(r => r.AppointmentId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class BillingProfileConfiguration : IEntityTypeConfiguration<BillingProfile>
{
    public void Configure(EntityTypeBuilder<BillingProfile> billing)
    {
        billing.HasKey(b => b.UserId);
        billing.Property(b => b.Name).HasMaxLength(150).IsRequired();
        billing.Property(b => b.TaxId).HasMaxLength(11).IsRequired();
        billing.Property(b => b.TaxOffice).HasMaxLength(100);
        billing.Property(b => b.Address).HasMaxLength(300).IsRequired();
        billing.HasOne<AppUser>().WithOne().HasForeignKey<BillingProfile>(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
