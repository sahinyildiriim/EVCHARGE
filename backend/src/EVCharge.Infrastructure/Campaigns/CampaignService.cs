using EVCharge.Core.Campaigns;
using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Stations;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EVCharge.Infrastructure.Campaigns;

public sealed class CampaignService(AppDbContext db, TimeProvider clock) : ICampaignService
{
    public async Task<IReadOnlyList<CampaignDto>> ListAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var mine = await db.DriverCampaigns.AsNoTracking()
            .Include(d => d.Campaign)
            .Where(d => d.UserId == userId)
            .ToListAsync(ct);
        var mineIds = mine.Select(d => d.CampaignId).ToList();

        var open = await Open(db.Campaigns.AsNoTracking(), now)
            .Where(c => !mineIds.Contains(c.Id))
            .ToListAsync(ct);

        // Waiting ones first, then ones that can be added, then used ones; soonest to end first.
        return mine.Where(d => d.UsedAt is null).Select(d => ToDto(d.Campaign!, d))
            .Concat(open.Select(c => ToDto(c, null)))
            .OrderBy(c => c.Status switch
            {
                DriverCampaignStatus.Added => 0,
                DriverCampaignStatus.NotAdded => 1,
                _ => 2,
            })
            .ThenBy(c => c.EndsAt ?? DateTimeOffset.MaxValue)
            .Concat(mine.Where(d => d.UsedAt is not null).OrderByDescending(d => d.UsedAt).Select(d => ToDto(d.Campaign!, d)))
            .ToList();
    }

    public async Task<CampaignDto> RedeemAsync(Guid userId, string code, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var normalized = code.Trim().ToUpperInvariant();
        var campaign = await db.Campaigns.SingleOrDefaultAsync(c => c.Code == normalized && c.IsActive, ct)
            ?? throw new NotFoundException("campaign_not_found", "Bu kodla bir kampanya bulunamadı.");

        if (campaign.StartsAt > now)
        {
            throw new ConflictException("campaign_not_started", "Bu kampanya henüz başlamadı.");
        }

        if (campaign.EndsAt < now)
        {
            throw new ConflictException("campaign_expired", "Bu kampanyanın süresi doldu.");
        }

        if (campaign.TotalQuota <= campaign.UsedCount)
        {
            throw new ConflictException("campaign_exhausted", "Bu kampanyanın kullanım hakları tükendi.");
        }

        var added = new DriverCampaign { UserId = userId, CampaignId = campaign.Id, AddedAt = now };
        db.DriverCampaigns.Add(added);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("campaign_already_added", "Bu kampanya zaten hesabınızda.");
        }

        return ToDto(campaign, added);
    }

    /// <summary>
    /// Gives a completed session the best discount among the driver's waiting campaigns that
    /// fit it, and uses that campaign up. Runs inside the session's transaction; the caller saves.
    /// Returns the discount (zero when none fits) and the code.
    /// </summary>
    internal static async Task<(decimal Discount, string? Code)> ApplyBestAsync(
        AppDbContext db, ChargingSession session, decimal grossAmount, DateTimeOffset at, CancellationToken ct)
    {
        if (grossAmount <= 0)
        {
            return (0, null);
        }

        var station = await db.Stations.AsNoTracking()
            .Where(s => s.Id == session.StationId).Select(s => new { s.IsGreen }).SingleAsync(ct);
        var type = await db.Connectors.AsNoTracking()
            .Where(c => c.Id == session.ConnectorId).Select(c => c.Type).SingleAsync(ct);
        var current = ConnectorTypes.CurrentOf(type);

        var candidates = await db.DriverCampaigns
            .Include(d => d.Campaign)
            .Where(d => d.UserId == session.UserId && d.UsedAt == null)
            .Where(d => d.Campaign!.IsActive
                && (d.Campaign.StartsAt == null || d.Campaign.StartsAt <= at)
                && (d.Campaign.EndsAt == null || d.Campaign.EndsAt >= at)
                && (!d.Campaign.GreenStationsOnly || station.IsGreen)
                && (d.Campaign.Current == null || d.Campaign.Current == current)
                && (d.Campaign.TotalQuota == null || d.Campaign.UsedCount < d.Campaign.TotalQuota))
            .ToListAsync(ct);

        foreach (var candidate in candidates
                     .Select(d => (Added: d, Discount: DiscountOf(d.Campaign!, grossAmount)))
                     .OrderByDescending(x => x.Discount))
        {
            // Takes one from the quota only if one is left, even with drivers finishing at once.
            var taken = await db.Campaigns
                .Where(c => c.Id == candidate.Added.CampaignId && (c.TotalQuota == null || c.UsedCount < c.TotalQuota))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount + 1), ct);
            if (taken == 0)
            {
                continue;
            }

            candidate.Added.UsedAt = at;
            candidate.Added.SessionId = session.Id;
            candidate.Added.DiscountAmount = candidate.Discount;
            return (candidate.Discount, candidate.Added.Campaign!.Code);
        }

        return (0, null);
    }

    public static decimal DiscountOf(Campaign campaign, decimal grossAmount) =>
        Math.Min(
            Math.Round(grossAmount * campaign.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero),
            Math.Min(campaign.MaxDiscountAmount, grossAmount));

    /// <summary>Campaigns that can be added right now.</summary>
    private static IQueryable<Campaign> Open(IQueryable<Campaign> campaigns, DateTimeOffset now) =>
        campaigns.Where(c => c.IsActive
            && (c.StartsAt == null || c.StartsAt <= now)
            && (c.EndsAt == null || c.EndsAt >= now)
            && (c.TotalQuota == null || c.UsedCount < c.TotalQuota));

    private static CampaignDto ToDto(Campaign c, DriverCampaign? added) => new(
        c.Id, c.Code, c.Title, c.Description, c.DiscountPercent, c.MaxDiscountAmount, c.GreenStationsOnly, c.Current,
        c.StartsAt, c.EndsAt,
        added is null ? DriverCampaignStatus.NotAdded
            : added.UsedAt is null ? DriverCampaignStatus.Added
            : DriverCampaignStatus.Used,
        added?.UsedAt, added?.DiscountAmount, added?.SessionId);
}

public sealed class AdminCampaignService(AppDbContext db, TimeProvider clock) : IAdminCampaignService
{
    public async Task<IReadOnlyList<AdminCampaignDto>> ListAsync(CancellationToken ct) =>
        await Project(db.Campaigns.AsNoTracking().OrderByDescending(c => c.CreatedAt)).ToListAsync(ct);

    public async Task<AdminCampaignDto> CreateAsync(SaveCampaignRequest request, CancellationToken ct)
    {
        Validate(request);
        var campaign = new Campaign { Code = request.Code.Trim().ToUpperInvariant(), CreatedAt = clock.GetUtcNow() };
        Apply(campaign, request);
        db.Campaigns.Add(campaign);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("campaign_code_taken", "Bu kodla bir kampanya zaten var.");
        }

        return await GetAsync(campaign.Id, ct);
    }

    public async Task<AdminCampaignDto> UpdateAsync(int campaignId, SaveCampaignRequest request, CancellationToken ct)
    {
        Validate(request);
        var campaign = await db.Campaigns.SingleOrDefaultAsync(c => c.Id == campaignId, ct)
            ?? throw new NotFoundException("campaign_not_found", "Kampanya bulunamadı.");
        if (!string.Equals(campaign.Code, request.Code.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw ValidationFailedException.ForField("campaign_code_fixed", "code", "Kampanya kodu değiştirilemez.");
        }

        if (request.TotalQuota < campaign.UsedCount)
        {
            throw ValidationFailedException.ForField("quota_below_used", "totalQuota",
                $"Kota şimdiye kadarki kullanımdan ({campaign.UsedCount}) az olamaz.");
        }

        Apply(campaign, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(campaign.Id, ct);
    }

    private Task<AdminCampaignDto> GetAsync(int id, CancellationToken ct) =>
        Project(db.Campaigns.AsNoTracking().Where(c => c.Id == id)).SingleAsync(ct);

    private IQueryable<AdminCampaignDto> Project(IQueryable<Campaign> campaigns) =>
        campaigns.Select(c => new AdminCampaignDto(
            c.Id, c.Code, c.Title, c.Description, c.DiscountPercent, c.MaxDiscountAmount, c.GreenStationsOnly, c.Current,
            c.StartsAt, c.EndsAt, c.TotalQuota, c.UsedCount,
            db.DriverCampaigns.Count(d => d.CampaignId == c.Id),
            c.IsActive, c.CreatedAt));

    private static void Validate(SaveCampaignRequest request)
    {
        if (request.StartsAt is { } start && request.EndsAt is { } end && end <= start)
        {
            throw ValidationFailedException.ForField("campaign_window_invalid", "endsAt", "Bitiş tarihi başlangıçtan sonra olmalı.");
        }
    }

    private static void Apply(Campaign campaign, SaveCampaignRequest request)
    {
        campaign.Title = request.Title.Trim();
        campaign.Description = request.Description.Trim();
        campaign.DiscountPercent = request.DiscountPercent;
        campaign.MaxDiscountAmount = request.MaxDiscountAmount;
        campaign.GreenStationsOnly = request.GreenStationsOnly;
        campaign.Current = request.Current;
        // Clients may send any offset; timestamptz columns take UTC only.
        campaign.StartsAt = request.StartsAt?.ToUniversalTime();
        campaign.EndsAt = request.EndsAt?.ToUniversalTime();
        campaign.TotalQuota = request.TotalQuota;
        campaign.IsActive = request.IsActive;
    }
}
