using EVCharge.Core.Entities;
using EVCharge.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace EVCharge.Api.Tests.Infrastructure;

/// <summary>
/// Puts stations straight into the database. Each test works around its own spot on the map,
/// far from every other test's, so tests sharing the database do not see each other's stations.
/// </summary>
public static class TestData
{
    private static int _area;

    /// <summary>A fresh point no other test uses: spread over the southern hemisphere, far from Istanbul.</summary>
    public static (double Latitude, double Longitude) NewArea()
    {
        var n = Interlocked.Increment(ref _area);
        return (-60 + n % 100 * 1.0, -170 + n / 100 * 3.0);
    }

    public static string NewToken() => $"t{Guid.NewGuid():N}"[..12];

    public static async Task<Station> AddStationAsync(
        this ApiFactory factory,
        string name,
        double latitude,
        double longitude,
        params (ConnectorType Type, decimal PowerKw, decimal Price, ConnectorStatus Status)[] connectors)
    {
        return await factory.AddStationAsync(name, latitude, longitude, configure: null, connectors);
    }

    public static async Task<Station> AddStationAsync(
        this ApiFactory factory,
        string name,
        double latitude,
        double longitude,
        Action<Station>? configure,
        params (ConnectorType Type, decimal PowerKw, decimal Price, ConnectorStatus Status)[] connectors)
    {
        var station = new Station
        {
            Name = name,
            Address = $"{name} Cad. No: 1, Test",
            City = "Test",
            Latitude = latitude,
            Longitude = longitude,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            Connectors = connectors.Select(c => new Connector
            {
                Type = c.Type,
                PowerKw = c.PowerKw,
                PricePerKwh = c.Price,
                Status = c.Status,
            }).ToList(),
        };
        configure?.Invoke(station);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Stations.Add(station);
        await db.SaveChangesAsync();
        return station;
    }

    public static (ConnectorType, decimal, decimal, ConnectorStatus) Socket(
        ConnectorType type, decimal powerKw, decimal price = 10m, ConnectorStatus status = ConnectorStatus.Available) =>
        (type, powerKw, price, status);

    /// <summary>A point about <paramref name="km"/> kilometres north of the given one.</summary>
    public static (double Latitude, double Longitude) North(this (double Latitude, double Longitude) point, double km) =>
        (point.Latitude + km / 111.2, point.Longitude);
}
