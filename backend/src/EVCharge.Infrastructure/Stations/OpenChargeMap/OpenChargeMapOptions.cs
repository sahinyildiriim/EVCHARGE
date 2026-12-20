namespace EVCharge.Infrastructure.Stations.OpenChargeMap;

/// <summary>The "OpenChargeMap" configuration section. The API key comes from user-secrets.</summary>
public sealed class OpenChargeMapOptions
{
    public const string Section = "OpenChargeMap";

    public string BaseUrl { get; set; } = "https://api.openchargemap.io/v3/";

    /// <summary>From openchargemap.org › My Apps. Empty disables the import.</summary>
    public string ApiKey { get; set; } = string.Empty;

    public string CountryCode { get; set; } = "TR";

    /// <summary>
    /// The city every imported station is filed under. The source spells it several ways
    /// ("İstanbul", "Istanbul", a district, nothing), so the import region names it instead.
    /// </summary>
    public string CityName { get; set; } = "İstanbul";

    /// <summary>The import asks for everything within <see cref="RadiusKm"/> of this point...</summary>
    public double CenterLatitude { get; set; } = 41.03;
    public double CenterLongitude { get; set; } = 28.98;
    public double RadiusKm { get; set; } = 90;

    /// <summary>...and keeps what falls inside this box: Istanbul from Silivri to Şile.</summary>
    public double MinLatitude { get; set; } = 40.80;
    public double MaxLatitude { get; set; } = 41.60;
    public double MinLongitude { get; set; } = 27.95;
    public double MaxLongitude { get; set; } = 29.95;

    /// <summary>
    /// The most results one request returns. Reaching it means the list may be cut short, so
    /// stations missing from it are not deactivated.
    /// </summary>
    public int MaxResults { get; set; } = 5000;
}

/// <summary>The "Pricing" section: prices for stations whose source gives none.</summary>
public sealed class PricingOptions
{
    public const string Section = "Pricing";

    public decimal DefaultAcPricePerKwh { get; set; } = 9.90m;
    public decimal DefaultDcPricePerKwh { get; set; } = 14.90m;
}
