using System.ComponentModel.DataAnnotations;
using EVCharge.Core.Entities;

namespace EVCharge.Core.Stations;

/// <summary>
/// Query for the station list and map. Every filter is optional. With a position, results come
/// nearest first and carry their distance; without one, by name.
/// </summary>
public sealed record StationQuery
{
    [Range(-90, 90, ErrorMessage = "Enlem -90 ile 90 arasında olmalı.")]
    public double? Latitude { get; init; }

    [Range(-180, 180, ErrorMessage = "Boylam -180 ile 180 arasında olmalı.")]
    public double? Longitude { get; init; }

    /// <summary>Only stations this close to the position. Needs latitude and longitude.</summary>
    [Range(0.1, 500, ErrorMessage = "Yarıçap 0,1 ile 500 km arasında olmalı.")]
    public double? RadiusKm { get; init; }

    /// <summary>The visible map area: south-west and north-east corners.</summary>
    [Range(-90, 90)] public double? MinLatitude { get; init; }
    [Range(-180, 180)] public double? MinLongitude { get; init; }
    [Range(-90, 90)] public double? MaxLatitude { get; init; }
    [Range(-180, 180)] public double? MaxLongitude { get; init; }

    /// <summary>Stations with a connector of any of these types (and in the power range, if given).</summary>
    public List<ConnectorType>? ConnectorTypes { get; init; }

    [Range(0, 1000, ErrorMessage = "Güç 0 ile 1000 kW arasında olmalı.")]
    public decimal? MinPowerKw { get; init; }

    [Range(0, 1000, ErrorMessage = "Güç 0 ile 1000 kW arasında olmalı.")]
    public decimal? MaxPowerKw { get; init; }

    public StationUsage? Usage { get; init; }
    public bool AvailableOnly { get; init; }
    public bool GreenOnly { get; init; }
    public bool FavoritesOnly { get; init; }

    /// <summary>Part of the name or the address.</summary>
    [StringLength(100)]
    public string? Search { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 500, ErrorMessage = "Sayfa boyutu 1 ile 500 arasında olmalı.")]
    public int PageSize { get; init; } = 50;
}

public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int PageNumber, int PageSize);

public enum StationAvailability
{
    /// <summary>At least one connector can be used now.</summary>
    Available,

    /// <summary>Every working connector is in use or booked right now.</summary>
    Busy,

    /// <summary>No connector works.</summary>
    Offline,
}

public sealed record StationSummary(
    int Id,
    string Name,
    string Address,
    double Latitude,
    double Longitude,
    double? DistanceKm,
    decimal MaxPowerKw,
    IReadOnlyList<ConnectorType> ConnectorTypes,
    decimal? MinPricePerKwh,
    StationAvailability Availability,
    StationUsage Usage,
    bool IsGreen,
    bool IsFavorite,
    string? NetworkName);

public sealed record ConnectorDto(
    int Id,
    ConnectorType Type,
    CurrentType Current,
    decimal PowerKw,
    decimal PricePerKwh,
    ConnectorStatus Status,
    // InUse: charging a car or held by an appointment right now.
    bool InUse);

/// <summary>Where the data comes from; apps must show it (Open Charge Map's license asks for it).</summary>
public sealed record DataAttribution(string Provider, string? License);

public sealed record StationDetail(
    int Id,
    string Name,
    string Address,
    string? City,
    double Latitude,
    double Longitude,
    double? DistanceKm,
    StationAvailability Availability,
    StationUsage Usage,
    bool IsGreen,
    bool IsFavorite,
    string? NetworkName,
    IReadOnlyList<ConnectorDto> Connectors,
    DataAttribution? Attribution);

public interface IStationService
{
    Task<Page<StationSummary>> SearchAsync(Guid userId, StationQuery query, CancellationToken ct);

    /// <summary>The station, with its distance when a position is given.</summary>
    Task<StationDetail> GetAsync(Guid userId, int stationId, double? latitude, double? longitude, CancellationToken ct);

    /// <summary>Idempotent: adding a favourite twice, or removing one that is not, is fine.</summary>
    Task AddFavoriteAsync(Guid userId, int stationId, CancellationToken ct);
    Task RemoveFavoriteAsync(Guid userId, int stationId, CancellationToken ct);
}

/// <summary>What one import run did.</summary>
public sealed record StationImportResult(
    int Fetched,
    int Created,
    int Updated,
    int Deactivated,
    int Skipped,
    IReadOnlyList<string> Warnings);

public interface IStationImporter
{
    Task<StationImportResult> ImportAsync(CancellationToken ct);
}
