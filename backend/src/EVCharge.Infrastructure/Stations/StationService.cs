using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Stations;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Infrastructure.Stations;

public sealed class StationService(AppDbContext db, TimeProvider clock) : IStationService
{
    private const double EarthRadiusKm = 6371.0;
    private const double KmPerDegreeLatitude = 111.32;
    private const double Radians = Math.PI / 180.0;

    public async Task<Page<StationSummary>> SearchAsync(Guid userId, StationQuery query, CancellationToken ct)
    {
        ValidatePosition(query);

        var now = clock.GetUtcNow();
        var charging = ChargingConnectors();
        var booked = BookedConnectors(now);
        var stations = Filter(db.Stations.AsNoTracking().Where(s => s.IsActive), userId, query, charging, booked);
        var hasPosition = query.Latitude is not null && query.Longitude is not null;
        var lat = query.Latitude ?? 0;
        var lng = query.Longitude ?? 0;

        // Haversine distance, computed by PostgreSQL. Without a position it is not needed.
        var withDistance = hasPosition
            ? stations.Select(s => new
            {
                Station = s,
                DistanceKm = (double?)(2 * EarthRadiusKm * Math.Asin(Math.Sqrt(
                    Math.Pow(Math.Sin((s.Latitude - lat) * Radians / 2), 2)
                    + Math.Cos(lat * Radians) * Math.Cos(s.Latitude * Radians)
                    * Math.Pow(Math.Sin((s.Longitude - lng) * Radians / 2), 2)))),
            })
            : stations.Select(s => new { Station = s, DistanceKm = (double?)null });

        if (hasPosition && query.RadiusKm is { } radius)
        {
            withDistance = withDistance.Where(x => x.DistanceKm <= radius);
        }

        var ordered = hasPosition
            ? withDistance.OrderBy(x => x.DistanceKm).ThenBy(x => x.Station.Id)
            : withDistance.OrderBy(x => x.Station.Name).ThenBy(x => x.Station.Id);

        var total = await ordered.CountAsync(ct);
        var rows = await ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new
            {
                x.Station.Id,
                x.Station.Name,
                x.Station.Address,
                x.Station.Latitude,
                x.Station.Longitude,
                x.DistanceKm,
                MaxPowerKw = x.Station.Connectors.Max(c => (decimal?)c.PowerKw) ?? 0,
                Types = x.Station.Connectors.Select(c => c.Type).Distinct().ToList(),
                MinPrice = x.Station.Connectors
                    .Where(c => c.Status == ConnectorStatus.Available)
                    .Min(c => (decimal?)c.PricePerKwh),
                AnyWorking = x.Station.Connectors.Any(c => c.Status == ConnectorStatus.Available),
                AnyFree = x.Station.Connectors.Any(c => c.Status == ConnectorStatus.Available
                    && !charging.Contains(c.Id) && !booked.Contains(c.Id)),
                x.Station.Usage,
                x.Station.IsGreen,
                IsFavorite = x.Station.Favorites.Any(f => f.UserId == userId),
                x.Station.NetworkName,
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new StationSummary(
                r.Id,
                r.Name,
                r.Address,
                r.Latitude,
                r.Longitude,
                RoundKm(r.DistanceKm),
                r.MaxPowerKw,
                r.Types.Order().ToList(),
                r.MinPrice,
                AvailabilityOf(r.AnyWorking, r.AnyFree),
                r.Usage,
                r.IsGreen,
                r.IsFavorite,
                r.NetworkName))
            .ToList();

        return new Page<StationSummary>(items, total, query.Page, query.PageSize);
    }

    public async Task<StationDetail> GetAsync(
        Guid userId, int stationId, double? latitude, double? longitude, CancellationToken ct)
    {
        var station = await db.Stations.AsNoTracking()
            .Where(s => s.Id == stationId && s.IsActive)
            .Select(s => new
            {
                Station = s,
                Connectors = s.Connectors.OrderBy(c => c.PowerKw).ThenBy(c => c.Id).ToList(),
                IsFavorite = s.Favorites.Any(f => f.UserId == userId),
            })
            .SingleOrDefaultAsync(ct)
            ?? throw StationNotFound();

        var s = station.Station;
        var ids = station.Connectors.Select(c => c.Id).ToList();
        var inUse = (await ChargingConnectors().Where(id => ids.Contains(id))
                .Concat(BookedConnectors(clock.GetUtcNow()).Where(id => ids.Contains(id)))
                .ToListAsync(ct))
            .ToHashSet();
        var working = station.Connectors.Where(c => c.Status == ConnectorStatus.Available).ToList();
        double? distance = latitude is { } lat && longitude is { } lng
            ? HaversineKm(lat, lng, s.Latitude, s.Longitude)
            : null;

        return new StationDetail(
            s.Id,
            s.Name,
            s.Address,
            s.City,
            s.Latitude,
            s.Longitude,
            RoundKm(distance),
            AvailabilityOf(working.Count > 0, working.Any(c => !inUse.Contains(c.Id))),
            s.Usage,
            s.IsGreen,
            station.IsFavorite,
            s.NetworkName,
            station.Connectors.Select(c => new ConnectorDto(
                c.Id, c.Type, ConnectorTypes.CurrentOf(c.Type), c.PowerKw, c.PricePerKwh, c.Status, inUse.Contains(c.Id)))
                .ToList(),
            s.DataProvider is null ? null : new DataAttribution(s.DataProvider, s.DataLicense));
    }

    public async Task AddFavoriteAsync(Guid userId, int stationId, CancellationToken ct)
    {
        if (!await db.Stations.AnyAsync(s => s.Id == stationId && s.IsActive, ct))
        {
            throw StationNotFound();
        }

        // INSERT ... ON CONFLICT DO NOTHING: a second tap, or two at once, is harmless.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO favorite_stations (user_id, station_id, created_at)
            VALUES ({userId}, {stationId}, {clock.GetUtcNow()})
            ON CONFLICT DO NOTHING
            """, ct);
    }

    public Task RemoveFavoriteAsync(Guid userId, int stationId, CancellationToken ct) =>
        db.FavoriteStations
            .Where(f => f.UserId == userId && f.StationId == stationId)
            .ExecuteDeleteAsync(ct);

    private static IQueryable<Station> Filter(
        IQueryable<Station> stations, Guid userId, StationQuery query, IQueryable<int> charging, IQueryable<int> booked)
    {
        if (query.Latitude is { } lat && query.Longitude is { } lng && query.RadiusKm is { } radius)
        {
            // A box around the circle, so the index narrows the rows before the exact distance.
            var dLat = radius / KmPerDegreeLatitude;
            var dLng = radius / (KmPerDegreeLatitude * Math.Max(Math.Cos(lat * Radians), 0.01));
            stations = stations.Where(s =>
                s.Latitude >= lat - dLat && s.Latitude <= lat + dLat
                && s.Longitude >= lng - dLng && s.Longitude <= lng + dLng);
        }

        if (query is { MinLatitude: { } minLat, MaxLatitude: { } maxLat, MinLongitude: { } minLng, MaxLongitude: { } maxLng })
        {
            stations = stations.Where(s =>
                s.Latitude >= minLat && s.Latitude <= maxLat
                && s.Longitude >= minLng && s.Longitude <= maxLng);
        }

        // Type and power apply to the same connector: "a CCS2 socket of at least 100 kW".
        var types = query.ConnectorTypes is { Count: > 0 } list ? list.Distinct().ToList() : null;
        if (types is not null || query.MinPowerKw is not null || query.MaxPowerKw is not null)
        {
            var min = query.MinPowerKw;
            var max = query.MaxPowerKw;
            stations = stations.Where(s => s.Connectors.Any(c =>
                (types == null || types.Contains(c.Type))
                && (min == null || c.PowerKw >= min)
                && (max == null || c.PowerKw <= max)));
        }

        if (query.Usage is { } usage)
        {
            stations = stations.Where(s => s.Usage == usage);
        }

        if (query.AvailableOnly)
        {
            stations = stations.Where(s => s.Connectors.Any(c => c.Status == ConnectorStatus.Available
                && !charging.Contains(c.Id) && !booked.Contains(c.Id)));
        }

        if (query.GreenOnly)
        {
            stations = stations.Where(s => s.IsGreen);
        }

        if (query.FavoritesOnly)
        {
            stations = stations.Where(s => s.Favorites.Any(f => f.UserId == userId));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLike(query.Search.Trim())}%";
            stations = stations.Where(s =>
                EF.Functions.ILike(s.Name, pattern, @"\") || EF.Functions.ILike(s.Address, pattern, @"\"));
        }

        return stations;
    }

    private static void ValidatePosition(StationQuery query)
    {
        if ((query.Latitude is null) != (query.Longitude is null))
        {
            throw ValidationFailedException.ForField(
                "position_incomplete", "latitude", "Konum için enlem ve boylam birlikte verilmeli.");
        }

        if (query.RadiusKm is not null && query.Latitude is null)
        {
            throw ValidationFailedException.ForField(
                "radius_without_position", "radiusKm", "Yarıçapla arama için konum gerekli.");
        }

        var corners = new[] { query.MinLatitude, query.MinLongitude, query.MaxLatitude, query.MaxLongitude };
        if (corners.Any(c => c is not null) && corners.Any(c => c is null))
        {
            throw ValidationFailedException.ForField(
                "bounds_incomplete", "minLatitude", "Harita alanı için dört köşe değeri de verilmeli.");
        }

        if (query.MinPowerKw > query.MaxPowerKw)
        {
            throw ValidationFailedException.ForField(
                "power_range_invalid", "minPowerKw", "En düşük güç en yüksek güçten büyük olamaz.");
        }
    }

    /// <summary>Connectors a car is charging on.</summary>
    private IQueryable<int> ChargingConnectors() =>
        db.ChargingSessions.Where(x => x.Status == ChargingSessionStatus.Active).Select(x => x.ConnectorId);

    /// <summary>Connectors held by an appointment whose window includes <paramref name="now"/>.</summary>
    private IQueryable<int> BookedConnectors(DateTimeOffset now) =>
        db.Appointments
            .Where(a => a.Status == AppointmentStatus.Confirmed && a.StartsAt <= now && a.EndsAt > now)
            .Select(a => a.ConnectorId);

    private static StationAvailability AvailabilityOf(bool anyWorking, bool anyFree) =>
        anyFree ? StationAvailability.Available
        : anyWorking ? StationAvailability.Busy
        : StationAvailability.Offline;

    private static double HaversineKm(double lat1, double lng1, double lat2, double lng2)
    {
        var dLat = (lat2 - lat1) * Radians;
        var dLng = (lng2 - lng1) * Radians;
        var a = Math.Pow(Math.Sin(dLat / 2), 2)
            + Math.Cos(lat1 * Radians) * Math.Cos(lat2 * Radians) * Math.Pow(Math.Sin(dLng / 2), 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(a));
    }

    private static double? RoundKm(double? km) => km is null ? null : Math.Round(km.Value, 2);

    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private static NotFoundException StationNotFound() =>
        new("station_not_found", "İstasyon bulunamadı.");
}
