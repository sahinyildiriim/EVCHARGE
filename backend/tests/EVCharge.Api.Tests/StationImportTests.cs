using System.Net;
using System.Text.Json;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Auth;
using EVCharge.Core.Entities;
using EVCharge.Core.Stations;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static EVCharge.Api.Tests.Infrastructure.ApiClient;

namespace EVCharge.Api.Tests;

/// <summary>Its own database: the import's counts must not depend on other tests.</summary>
public sealed class ImportApiFactory : ApiFactory;

public sealed class StationImportTests(ImportApiFactory factory) : IClassFixture<ImportApiFactory>
{
    private const string ImportUrl = "/api/admin/stations/import/open-charge-map";
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Only_admins_may_run_the_import()
    {
        var driver = await _client.RegisterAsync();

        var response = await _client.SendAsync(Authed(HttpMethod.Post, ImportUrl, driver.AccessToken));

        await response.ProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Import_adds_updates_and_deactivates_while_keeping_our_own_data()
    {
        var admin = await AdminAsync();

        // 1. First run: three bookable stations; a Type 1-only one, a planned one and Ankara are left out.
        factory.OpenChargeMap.ResponseJson = Serialize(Kanyon(type2PowerKw: 22), PrivateHotel(), Type1Only(),
            Ankara(), Planned(), ChademoByTitle());
        var first = await ImportAsync(admin);

        Assert.Equal((6, 3, 0, 0, 2), (first.Fetched, first.Created, first.Updated, first.Deactivated, first.Skipped));
        Assert.Empty(first.Warnings);
        Assert.Equal(FakeOpenChargeMap.ApiKey, factory.OpenChargeMap.LastRequest!.Headers.GetValues("X-API-Key").Single());
        Assert.DoesNotContain("key", factory.OpenChargeMap.LastRequest.RequestUri!.Query, StringComparison.OrdinalIgnoreCase);

        var kanyon = await StationAsync("1001");
        Assert.Equal(("ZES Kanyon", "ZES", "İstanbul", StationUsage.Public), (kanyon.Name, kanyon.NetworkName, kanyon.City, kanyon.Usage));
        Assert.Equal("Büyükdere Cad. No:185, Levent, İstanbul", kanyon.Address);
        Assert.Equal(
            [("5001-1", ConnectorType.Ccs2, 120m, 14.90m), ("5001-2", ConnectorType.Ccs2, 120m, 14.90m), ("5002", ConnectorType.Type2, 22m, 9.90m)],
            kanyon.Connectors.OrderBy(c => c.ExternalId).Select(c => (c.ExternalId!, c.Type, c.PowerKw, c.PricePerKwh)));

        var hotel = await StationAsync("1002");
        Assert.Equal(StationUsage.Restricted, hotel.Usage);
        Assert.Null(hotel.NetworkName);
        Assert.Equal(12.8m, hotel.Connectors.Single().PowerKw); // 32 A × 400 V

        var chademo = await StationAsync("1006");
        Assert.Equal((ConnectorType.Chademo, ConnectorStatus.OutOfService),
            (chademo.Connectors.Single().Type, chademo.Connectors.Single().Status));

        // 2. Same data again: nothing to do.
        var again = await ImportAsync(admin);
        Assert.Equal((0, 0, 0), (again.Created, again.Updated, again.Deactivated));

        // 3. We set a price and the green flag; the source lowers a socket's power and drops the hotel.
        await WithDbAsync(async db =>
        {
            var station = await db.Stations.Include(s => s.Connectors).SingleAsync(s => s.ExternalId == "1001");
            station.IsGreen = true;
            station.Connectors.Single(c => c.ExternalId == "5001-1").PricePerKwh = 12.50m;
            await db.SaveChangesAsync();
        });
        factory.OpenChargeMap.ResponseJson = Serialize(Kanyon(type2PowerKw: 11), ChademoByTitle());

        var third = await ImportAsync(admin);

        Assert.Equal((0, 1, 1), (third.Created, third.Updated, third.Deactivated));
        kanyon = await StationAsync("1001");
        Assert.True(kanyon.IsGreen);
        Assert.Equal(12.50m, kanyon.Connectors.Single(c => c.ExternalId == "5001-1").PricePerKwh);
        Assert.Equal(11m, kanyon.Connectors.Single(c => c.ExternalId == "5002").PowerKw);
        Assert.False((await StationAsync("1002")).IsActive);

        // Drivers see the imported station with its attribution, and not the deactivated one.
        var driver = await _client.RegisterAsync();
        var detail = await (await _client.SendAsync(Authed(HttpMethod.Get, $"/api/stations/{kanyon.Id}", driver.AccessToken)))
            .ReadAsync<StationDetail>();
        Assert.Equal("Open Charge Map Contributors", detail.Attribution!.Provider);
        Assert.Contains("CC BY 4.0", detail.Attribution.License);
        var hotelId = (await StationAsync("1002")).Id;
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.SendAsync(Authed(HttpMethod.Get, $"/api/stations/{hotelId}", driver.AccessToken))).StatusCode);

        // 4. An answer cut at the result limit (100 in tests) proves nothing is gone: no deactivation.
        factory.OpenChargeMap.ResponseJson = Serialize(Enumerable.Range(0, 100)
            .Select(n => Poi(2000 + n, $"Toplu {n}", 41.0 + n * 0.001, 29.0, connections: [Connection(9000 + n, 25, 22)])).ToArray());

        var capped = await ImportAsync(admin);

        Assert.Equal((100, 0), (capped.Created, capped.Deactivated));
        Assert.Single(capped.Warnings);
        Assert.True((await StationAsync("1001")).IsActive);
    }

    [Fact]
    public async Task A_rejected_api_key_fails_the_import()
    {
        var admin = await AdminAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var options = scope.ServiceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<EVCharge.Infrastructure.Stations.OpenChargeMap.OpenChargeMapOptions>>();
        var original = options.Value.ApiKey;
        options.Value.ApiKey = "yanlis-anahtar";
        try
        {
            var response = await _client.SendAsync(Authed(HttpMethod.Post, ImportUrl, admin.AccessToken));
            await response.ProblemAsync(HttpStatusCode.InternalServerError, "server_error");
        }
        finally
        {
            options.Value.ApiKey = original;
        }
    }

    private async Task<AuthResponse> AdminAsync() =>
        await (await _client.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword)).ReadAsync<AuthResponse>();

    private async Task<StationImportResult> ImportAsync(AuthResponse admin) =>
        await (await _client.SendAsync(Authed(HttpMethod.Post, ImportUrl, admin.AccessToken))).ReadAsync<StationImportResult>();

    private async Task<Station> StationAsync(string externalId)
    {
        Station? station = null;
        await WithDbAsync(async db => station = await db.Stations.AsNoTracking().Include(s => s.Connectors)
            .SingleAsync(s => s.Source == StationSource.OpenChargeMap && s.ExternalId == externalId));
        return station!;
    }

    private async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    // Open Charge Map's POI format (GET /v3/poi?compact=false), trimmed to the fields that matter.

    private static string Serialize(params object[] pois) => JsonSerializer.Serialize(pois);

    private static object Kanyon(double type2PowerKw) => Poi(1001, "ZES Kanyon", 41.078, 29.011,
        connections: [Connection(5001, 33, 120, quantity: 2), Connection(5002, 25, type2PowerKw)],
        operatorInfo: new { ID = 3534, Title = "ZES" },
        address: new { Title = "ZES Kanyon", AddressLine1 = "Büyükdere Cad. No:185", AddressLine2 = (string?)null,
            Town = "Levent", StateOrProvince = "İstanbul", Latitude = 41.078, Longitude = 29.011 });

    private static object PrivateHotel() => Poi(1002, "Otel Otoparkı", 41.04, 28.98,
        connections: [new { ID = 5003, ConnectionTypeID = 1036, ConnectionType = new { ID = 1036, Title = "Type 2 (Tethered Connector) " },
            PowerKW = (double?)null, Amps = 32, Voltage = 400, CurrentTypeID = 30, Quantity = 1,
            StatusType = new { ID = 50, Title = "Operational", IsOperational = true } }],
        usage: new { ID = 6, Title = "Private - For Staff, Visitors or Customers", IsMembershipRequired = false, IsAccessKeyRequired = false },
        operatorInfo: new { ID = 1, Title = "(Unknown Operator)" });

    private static object Type1Only() => Poi(1003, "Eski Tip", 41.05, 29.05, connections: [Connection(5004, 1, 7)]);

    private static object Ankara() => Poi(1004, "Ankara Kızılay", 39.92, 32.85, connections: [Connection(5005, 33, 60)]);

    private static object Planned() => Poi(1005, "Yakında", 41.06, 29.06, connections: [Connection(5006, 33, 60)],
        status: new { ID = 150, Title = "Planned For Future Date", IsOperational = false });

    private static object ChademoByTitle() => Poi(1006, "Eski Hızlı Şarj", 41.10, 29.10,
        connections: [new { ID = 5007, ConnectionTypeID = 9999, ConnectionType = new { ID = 9999, Title = "CHAdeMO" },
            PowerKW = (double?)50, Amps = (int?)null, Voltage = (int?)null, CurrentTypeID = 30, Quantity = 1,
            StatusType = new { ID = 100, Title = "Not Operational", IsOperational = false } }]);

    private static object Connection(int id, int typeId, double powerKw, int quantity = 1) => new
    {
        ID = id,
        ConnectionTypeID = typeId,
        ConnectionType = new { ID = typeId, Title = $"Type {typeId}" },
        PowerKW = powerKw,
        CurrentTypeID = 10,
        Quantity = quantity,
        StatusType = new { ID = 50, Title = "Operational", IsOperational = true },
    };

    private static object Poi(
        int id, string title, double latitude, double longitude, object[] connections,
        object? usage = null, object? status = null, object? operatorInfo = null, object? address = null) => new
    {
        ID = id,
        AddressInfo = address ?? new
        {
            Title = title,
            AddressLine1 = $"{title} Sok. No:1",
            AddressLine2 = (string?)null,
            Town = "Kadıköy",
            StateOrProvince = "İstanbul",
            Latitude = latitude,
            Longitude = longitude,
        },
        OperatorInfo = operatorInfo,
        UsageType = usage ?? new { ID = 1, Title = "Public", IsMembershipRequired = false, IsAccessKeyRequired = false },
        StatusType = status ?? new { ID = 50, Title = "Operational", IsOperational = true },
        DataProvider = new
        {
            ID = 1,
            Title = "Open Charge Map Contributors",
            License = "Licensed under Creative Commons Attribution 4.0 International (CC BY 4.0)",
        },
        Connections = connections,
    };
}
