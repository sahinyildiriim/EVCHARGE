namespace EVCharge.Core.Entities;

/// <summary>
/// A percentage discount on the energy of one charge. A driver adds its code to the account;
/// the first completed session that meets the conditions gets the discount and uses it up.
/// The reservation fee is never discounted.
/// </summary>
public class Campaign
{
    public int Id { get; set; }

    /// <summary>Upper case, e.g. YESIL15. Unique.</summary>
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>1–100.</summary>
    public int DiscountPercent { get; set; }

    /// <summary>The most one charge is discounted by, in TRY.</summary>
    public decimal MaxDiscountAmount { get; set; }

    /// <summary>Only on stations that charge with green energy.</summary>
    public bool GreenStationsOnly { get; set; }

    /// <summary>Only on AC or only on DC sockets; null for both.</summary>
    public CurrentType? Current { get; set; }

    /// <summary>The code can be added, and applies to charges that end, within this window.</summary>
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }

    /// <summary>How many discounts it gives in total across drivers; null for no limit.</summary>
    public int? TotalQuota { get; set; }
    public int UsedCount { get; set; }

    /// <summary>Switched off by an admin: no longer listed, added or applied.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A campaign a driver added; used once, by one session.</summary>
public class DriverCampaign
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public int CampaignId { get; set; }
    public Campaign? Campaign { get; set; }
    public DateTimeOffset AddedAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }
    public int? SessionId { get; set; }
    public decimal? DiscountAmount { get; set; }
}
