using System.ComponentModel.DataAnnotations;
using EVCharge.Core.Entities;

namespace EVCharge.Core.Campaigns;

public enum DriverCampaignStatus
{
    /// <summary>Not on the driver's account.</summary>
    NotAdded,

    /// <summary>On the account, waiting for a charge that meets the conditions.</summary>
    Added,

    Used,
}

public sealed record CampaignDto(
    int Id,
    string Code,
    string Title,
    string Description,
    int DiscountPercent,
    decimal MaxDiscountAmount,
    bool GreenStationsOnly,
    CurrentType? Current,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    DriverCampaignStatus Status,
    DateTimeOffset? UsedAt,
    decimal? DiscountAmount,
    int? SessionId);

public sealed record RedeemCampaignRequest
{
    [Required(ErrorMessage = "Kampanya kodu gerekli.")]
    [StringLength(32, ErrorMessage = "Kampanya kodu en fazla 32 karakter olabilir.")]
    public string Code { get; init; } = string.Empty;
}

public interface ICampaignService
{
    /// <summary>Campaigns the driver can add now, and every campaign already on the account.</summary>
    Task<IReadOnlyList<CampaignDto>> ListAsync(Guid userId, CancellationToken ct);

    /// <summary>Adds a code to the account; it applies to the next charge that meets the conditions.</summary>
    Task<CampaignDto> RedeemAsync(Guid userId, string code, CancellationToken ct);
}

public sealed record SaveCampaignRequest
{
    /// <summary>Letters and digits; stored upper case. Cannot change after creation.</summary>
    [Required(ErrorMessage = "Kod gerekli.")]
    [RegularExpression(@"^[A-Za-z0-9]{3,32}$", ErrorMessage = "Kod 3–32 harf ya da rakam olmalı.")]
    public string Code { get; init; } = string.Empty;

    [Required(ErrorMessage = "Başlık gerekli.")]
    [StringLength(100, ErrorMessage = "Başlık en fazla 100 karakter olabilir.")]
    public string Title { get; init; } = string.Empty;

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    public string Description { get; init; } = string.Empty;

    [Range(1, 100, ErrorMessage = "İndirim yüzdesi 1 ile 100 arasında olmalı.")]
    public int DiscountPercent { get; init; }

    [Range(0.01, 100000, ErrorMessage = "En yüksek indirim tutarı sıfırdan büyük olmalı.")]
    public decimal MaxDiscountAmount { get; init; }

    public bool GreenStationsOnly { get; init; }
    public CurrentType? Current { get; init; }
    public DateTimeOffset? StartsAt { get; init; }
    public DateTimeOffset? EndsAt { get; init; }

    [Range(1, 10_000_000, ErrorMessage = "Kota en az 1 olmalı.")]
    public int? TotalQuota { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed record AdminCampaignDto(
    int Id,
    string Code,
    string Title,
    string Description,
    int DiscountPercent,
    decimal MaxDiscountAmount,
    bool GreenStationsOnly,
    CurrentType? Current,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int? TotalQuota,
    int UsedCount,
    int AddedCount,
    bool IsActive,
    DateTimeOffset CreatedAt);

public interface IAdminCampaignService
{
    Task<IReadOnlyList<AdminCampaignDto>> ListAsync(CancellationToken ct);
    Task<AdminCampaignDto> CreateAsync(SaveCampaignRequest request, CancellationToken ct);

    /// <summary>Changes everything but the code.</summary>
    Task<AdminCampaignDto> UpdateAsync(int campaignId, SaveCampaignRequest request, CancellationToken ct);
}
