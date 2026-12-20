using EVCharge.Core.Entities;
using EVCharge.Core.Stations;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EVCharge.Infrastructure.Stations.OpenChargeMap;

/// <summary>
/// Brings Istanbul's charge points from Open Charge Map into our database. Running it again
/// updates what changed at the source and keeps what is ours: prices, the green flag and the
/// operator that claimed a station. Nothing is deleted, since appointments point at connectors;
/// what disappears at the source is deactivated instead.
/// </summary>
public sealed class OpenChargeMapImporter(
    AppDbContext db,
    OpenChargeMapClient client,
    IOptions<OpenChargeMapOptions> ocmOptions,
    IOptions<PricingOptions> pricingOptions,
    TimeProvider clock,
    ILogger<OpenChargeMapImporter> logger) : IStationImporter
{
    public async Task<StationImportResult> ImportAsync(CancellationToken ct)
    {
        var o = ocmOptions.Value;
        var pois = await client.FetchAsync(ct);
        var warnings = new List<string>();

        var inArea = pois.Where(p => p.AddressInfo is { } a
            && a.Latitude >= o.MinLatitude && a.Latitude <= o.MaxLatitude
            && a.Longitude >= o.MinLongitude && a.Longitude <= o.MaxLongitude).ToList();

        var mapped = new Dictionary<string, MappedStation>();
        foreach (var poi in inArea)
        {
            if (OpenChargeMapMapper.Map(poi, o.CityName) is { } station)
            {
                mapped[station.ExternalId] = station;
            }
        }

        var existing = await db.Stations
            .Include(s => s.Connectors)
            .Where(s => s.Source == StationSource.OpenChargeMap)
            .ToDictionaryAsync(s => s.ExternalId!, ct);

        var now = clock.GetUtcNow();
        int created = 0, updated = 0, deactivated = 0;

        foreach (var source in mapped.Values)
        {
            if (existing.TryGetValue(source.ExternalId, out var station))
            {
                Apply(station, source);
                if (HasChanges(station))
                {
                    station.UpdatedAt = now;
                    updated++;
                }
            }
            else
            {
                station = new Station
                {
                    Source = StationSource.OpenChargeMap,
                    ExternalId = source.ExternalId,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                Apply(station, source);
                db.Stations.Add(station);
                created++;
            }
        }

        // A full answer means a station missing from it is gone at the source. A list cut at
        // the result limit proves nothing, so then nothing is deactivated.
        if (pois.Count >= o.MaxResults)
        {
            warnings.Add($"Open Charge Map returned the maximum of {o.MaxResults} results; the list may be " +
                "incomplete, so no station was deactivated. Raise OpenChargeMap:MaxResults.");
        }
        else
        {
            foreach (var station in existing.Values.Where(s => s.IsActive && !mapped.ContainsKey(s.ExternalId!)))
            {
                station.IsActive = false;
                station.UpdatedAt = now;
                deactivated++;
            }
        }

        await db.SaveChangesAsync(ct);

        var result = new StationImportResult(
            Fetched: pois.Count,
            Created: created,
            Updated: updated,
            Deactivated: deactivated,
            Skipped: inArea.Count - mapped.Count,
            Warnings: warnings);
        logger.LogInformation(
            "Open Charge Map import: {Fetched} fetched, {Created} created, {Updated} updated, {Deactivated} deactivated, {Skipped} skipped",
            result.Fetched, result.Created, result.Updated, result.Deactivated, result.Skipped);
        return result;
    }

    private void Apply(Station station, MappedStation source)
    {
        station.Name = source.Name;
        station.Address = source.Address;
        station.City = source.City;
        station.Latitude = source.Latitude;
        station.Longitude = source.Longitude;
        station.Usage = source.Usage;
        station.IsActive = source.IsOperational;
        station.NetworkName = source.NetworkName;
        station.DataProvider = source.DataProvider;
        station.DataLicense = source.DataLicense;

        var byId = station.Connectors.Where(c => c.ExternalId is not null).ToDictionary(c => c.ExternalId!);
        foreach (var connector in source.Connectors)
        {
            var status = connector.IsOperational ? ConnectorStatus.Available : ConnectorStatus.OutOfService;
            if (byId.Remove(connector.ExternalId, out var row))
            {
                if (row.Type != connector.Type)
                {
                    row.PricePerKwh = DefaultPrice(connector.Type);
                }

                row.Type = connector.Type;
                row.PowerKw = connector.PowerKw;
                row.Status = status;
            }
            else
            {
                station.Connectors.Add(new Connector
                {
                    ExternalId = connector.ExternalId,
                    Type = connector.Type,
                    PowerKw = connector.PowerKw,
                    PricePerKwh = DefaultPrice(connector.Type),
                    Status = status,
                });
            }
        }

        // Sockets the source no longer lists stay, out of service, for the bookings that use them.
        foreach (var gone in byId.Values)
        {
            gone.Status = ConnectorStatus.OutOfService;
        }
    }

    private decimal DefaultPrice(ConnectorType type) =>
        ConnectorTypes.CurrentOf(type) == CurrentType.AC
            ? pricingOptions.Value.DefaultAcPricePerKwh
            : pricingOptions.Value.DefaultDcPricePerKwh;

    private bool HasChanges(Station station) =>
        db.Entry(station).Properties.Any(p => p.IsModified)
        || station.Connectors.Any(c => db.Entry(c).State != EntityState.Unchanged);
}
