using System.Globalization;
using System.Net;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Entities;
using EVCharge.Core.Stations;
using static EVCharge.Api.Tests.Infrastructure.ApiClient;
using static EVCharge.Api.Tests.Infrastructure.TestData;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class StationTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Nearby_search_lists_the_nearest_first_within_the_radius()
    {
        var here = NewArea();
        await factory.AddStationAsync("Uzak", here.North(8).Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        await factory.AddStationAsync("Yakın", here.North(1).Latitude, here.Longitude, Socket(ConnectorType.Ccs2, 120));
        await factory.AddStationAsync("Çok uzak", here.North(40).Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        var auth = await _client.RegisterAsync();

        var page = await SearchAsync(auth, Near(here, radiusKm: 10));

        Assert.Equal(["Yakın", "Uzak"], page.Items.Select(s => s.Name));
        Assert.Equal(2, page.Total);
        Assert.InRange(page.Items[0].DistanceKm!.Value, 0.9, 1.1);
        Assert.InRange(page.Items[1].DistanceKm!.Value, 7.8, 8.2);
    }

    [Fact]
    public async Task A_summary_describes_the_station_at_a_glance()
    {
        var here = NewArea();
        await factory.AddStationAsync("Özet", here.Latitude, here.Longitude,
            Socket(ConnectorType.Type2, 22, price: 9.90m),
            Socket(ConnectorType.Ccs2, 180, price: 14.90m),
            Socket(ConnectorType.Ccs2, 180, price: 14.90m));
        var auth = await _client.RegisterAsync();

        var station = (await SearchAsync(auth, Near(here, radiusKm: 1))).Items.Single();

        Assert.Equal(180, station.MaxPowerKw);
        Assert.Equal([ConnectorType.Type2, ConnectorType.Ccs2], station.ConnectorTypes);
        Assert.Equal(9.90m, station.MinPricePerKwh);
        Assert.Equal(StationAvailability.Available, station.Availability);
        Assert.False(station.IsFavorite);
    }

    [Fact]
    public async Task Connector_type_and_power_filters_apply_to_the_same_socket()
    {
        var here = NewArea();
        // Fast AC is impossible, so this one has a CCS2 socket and a 22 kW one, but no fast CCS2.
        await factory.AddStationAsync("Yavaş CCS", here.Latitude, here.Longitude,
            Socket(ConnectorType.Ccs2, 50), Socket(ConnectorType.Type2, 22));
        await factory.AddStationAsync("Hızlı CCS", here.North(1).Latitude, here.Longitude,
            Socket(ConnectorType.Ccs2, 150));
        await factory.AddStationAsync("CHAdeMO", here.North(2).Latitude, here.Longitude,
            Socket(ConnectorType.Chademo, 100));
        var auth = await _client.RegisterAsync();

        var fastCcs = await SearchAsync(auth, Near(here, radiusKm: 5) + "&connectorTypes=ccs2&minPowerKw=100");
        var dc = await SearchAsync(auth, Near(here, radiusKm: 5) + "&connectorTypes=ccs2&connectorTypes=chademo");
        var upTo60 = await SearchAsync(auth, Near(here, radiusKm: 5) + "&maxPowerKw=60");

        Assert.Equal(["Hızlı CCS"], fastCcs.Items.Select(s => s.Name));
        Assert.Equal(["Yavaş CCS", "Hızlı CCS", "CHAdeMO"], dc.Items.Select(s => s.Name));
        Assert.Equal(["Yavaş CCS"], upTo60.Items.Select(s => s.Name));
    }

    [Fact]
    public async Task Usage_green_and_availability_filters()
    {
        var here = NewArea();
        await factory.AddStationAsync("Halka açık", here.Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        await factory.AddStationAsync("Kısıtlı yeşil", here.North(1).Latitude, here.Longitude,
            s => { s.Usage = StationUsage.Restricted; s.IsGreen = true; }, Socket(ConnectorType.Type2, 22));
        await factory.AddStationAsync("Arızalı", here.North(2).Latitude, here.Longitude,
            Socket(ConnectorType.Ccs2, 60, status: ConnectorStatus.OutOfService));
        var auth = await _client.RegisterAsync();

        var all = await SearchAsync(auth, Near(here, radiusKm: 5));
        var restricted = await SearchAsync(auth, Near(here, radiusKm: 5) + "&usage=restricted");
        var green = await SearchAsync(auth, Near(here, radiusKm: 5) + "&greenOnly=true");
        var available = await SearchAsync(auth, Near(here, radiusKm: 5) + "&availableOnly=true");

        Assert.Equal(StationAvailability.Offline, all.Items.Single(s => s.Name == "Arızalı").Availability);
        Assert.Null(all.Items.Single(s => s.Name == "Arızalı").MinPricePerKwh);
        Assert.Equal(["Kısıtlı yeşil"], restricted.Items.Select(s => s.Name));
        Assert.Equal(["Kısıtlı yeşil"], green.Items.Select(s => s.Name));
        Assert.Equal(["Halka açık", "Kısıtlı yeşil"], available.Items.Select(s => s.Name));
    }

    [Fact]
    public async Task Map_bounds_return_only_stations_inside_the_area()
    {
        var here = NewArea();
        await factory.AddStationAsync("İçeride", here.Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        await factory.AddStationAsync("Dışarıda", here.North(20).Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        var auth = await _client.RegisterAsync();

        var page = await SearchAsync(auth, Invariant(
            $"minLatitude={here.Latitude - 0.05}&maxLatitude={here.Latitude + 0.05}&minLongitude={here.Longitude - 0.05}&maxLongitude={here.Longitude + 0.05}"));

        Assert.Equal(["İçeride"], page.Items.Select(s => s.Name));
        Assert.Null(page.Items[0].DistanceKm);
    }

    [Fact]
    public async Task Text_search_matches_name_or_address_and_treats_wildcards_literally()
    {
        var token = NewToken();
        var here = NewArea();
        await factory.AddStationAsync($"{token} Merkez", here.Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        await factory.AddStationAsync($"{token} Sahil", here.Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        var auth = await _client.RegisterAsync();

        var byName = await SearchAsync(auth, $"search={token.ToUpperInvariant()}");
        var byAddress = await SearchAsync(auth, $"search={token}%20Sahil%20Cad");
        var wildcard = await SearchAsync(auth, $"search={token}%25");

        Assert.Equal([$"{token} Merkez", $"{token} Sahil"], byName.Items.Select(s => s.Name));
        Assert.Equal([$"{token} Sahil"], byAddress.Items.Select(s => s.Name));
        Assert.Empty(wildcard.Items);
    }

    [Fact]
    public async Task Results_come_in_pages()
    {
        var here = NewArea();
        for (var km = 1; km <= 5; km++)
        {
            await factory.AddStationAsync($"İstasyon {km}", here.North(km).Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        }

        var auth = await _client.RegisterAsync();

        var second = await SearchAsync(auth, Near(here, radiusKm: 10) + "&page=2&pageSize=2");

        Assert.Equal(5, second.Total);
        Assert.Equal(["İstasyon 3", "İstasyon 4"], second.Items.Select(s => s.Name));
    }

    [Fact]
    public async Task Incomplete_positions_and_ranges_are_refused()
    {
        var auth = await _client.RegisterAsync();

        await (await GetAsync(auth, "/api/stations?latitude=41")).ProblemAsync(HttpStatusCode.BadRequest, "position_incomplete");
        await (await GetAsync(auth, "/api/stations?radiusKm=5")).ProblemAsync(HttpStatusCode.BadRequest, "radius_without_position");
        await (await GetAsync(auth, "/api/stations?minLatitude=40")).ProblemAsync(HttpStatusCode.BadRequest, "bounds_incomplete");
        await (await GetAsync(auth, "/api/stations?minPowerKw=100&maxPowerKw=50"))
            .ProblemAsync(HttpStatusCode.BadRequest, "power_range_invalid");
        await (await GetAsync(auth, "/api/stations?connectorTypes=schuko"))
            .ProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
    }

    [Fact]
    public async Task Detail_lists_the_sockets_with_their_current_and_price()
    {
        var here = NewArea();
        var station = await factory.AddStationAsync("Detay", here.Latitude, here.Longitude,
            s => { s.DataProvider = "Open Charge Map Contributors"; s.DataLicense = "CC BY 4.0"; s.NetworkName = "Ağ"; },
            Socket(ConnectorType.Ccs2, 180, price: 14.90m),
            Socket(ConnectorType.Type2, 22, price: 9.90m, status: ConnectorStatus.OutOfService));
        var auth = await _client.RegisterAsync();

        var detail = await (await GetAsync(auth, Invariant(
            $"/api/stations/{station.Id}?latitude={here.North(2).Latitude}&longitude={here.Longitude}")))
            .ReadAsync<StationDetail>();

        Assert.Equal("Detay", detail.Name);
        Assert.Equal("Ağ", detail.NetworkName);
        Assert.InRange(detail.DistanceKm!.Value, 1.9, 2.1);
        Assert.Equal(new DataAttribution("Open Charge Map Contributors", "CC BY 4.0"), detail.Attribution);
        Assert.Collection(detail.Connectors,
            c => Assert.Equal((ConnectorType.Type2, CurrentType.AC, 22m, ConnectorStatus.OutOfService),
                (c.Type, c.Current, c.PowerKw, c.Status)),
            c => Assert.Equal((ConnectorType.Ccs2, CurrentType.DC, 180m, 14.90m), (c.Type, c.Current, c.PowerKw, c.PricePerKwh)));
    }

    [Fact]
    public async Task Inactive_and_unknown_stations_are_not_found()
    {
        var here = NewArea();
        var closed = await factory.AddStationAsync("Kapalı", here.Latitude, here.Longitude,
            s => s.IsActive = false, Socket(ConnectorType.Type2, 22));
        var auth = await _client.RegisterAsync();

        await (await GetAsync(auth, $"/api/stations/{closed.Id}")).ProblemAsync(HttpStatusCode.NotFound, "station_not_found");
        await (await GetAsync(auth, "/api/stations/999999999")).ProblemAsync(HttpStatusCode.NotFound, "station_not_found");
        Assert.Empty((await SearchAsync(auth, Near(here, radiusKm: 1))).Items);
    }

    [Fact]
    public async Task Favourites_belong_to_the_driver_and_can_be_set_twice()
    {
        var here = NewArea();
        var station = await factory.AddStationAsync("Favori", here.Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        await factory.AddStationAsync("Diğer", here.North(1).Latitude, here.Longitude, Socket(ConnectorType.Type2, 22));
        var me = await _client.RegisterAsync();
        var someoneElse = await _client.RegisterAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(me, HttpMethod.Put, $"/api/stations/{station.Id}/favorite")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(me, HttpMethod.Put, $"/api/stations/{station.Id}/favorite")).StatusCode);

        var mine = await SearchAsync(me, Near(here, radiusKm: 5) + "&favoritesOnly=true");
        var theirs = await SearchAsync(someoneElse, Near(here, radiusKm: 5));
        Assert.Equal(["Favori"], mine.Items.Select(s => s.Name));
        Assert.True(mine.Items[0].IsFavorite);
        Assert.All(theirs.Items, s => Assert.False(s.IsFavorite));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(me, HttpMethod.Delete, $"/api/stations/{station.Id}/favorite")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(me, HttpMethod.Delete, $"/api/stations/{station.Id}/favorite")).StatusCode);
        Assert.Empty((await SearchAsync(me, Near(here, radiusKm: 5) + "&favoritesOnly=true")).Items);
    }

    [Fact]
    public async Task Favouriting_an_unknown_station_is_not_found()
    {
        var auth = await _client.RegisterAsync();

        await (await SendAsync(auth, HttpMethod.Put, "/api/stations/999999999/favorite"))
            .ProblemAsync(HttpStatusCode.NotFound, "station_not_found");
    }

    [Fact]
    public async Task Stations_need_a_signed_in_user()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/stations")).StatusCode);
    }

    private static string Near((double Latitude, double Longitude) point, double radiusKm) =>
        Invariant($"latitude={point.Latitude}&longitude={point.Longitude}&radiusKm={radiusKm}");

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

    private Task<HttpResponseMessage> GetAsync(Core.Auth.AuthResponse auth, string url) =>
        _client.SendAsync(Authed(HttpMethod.Get, url, auth.AccessToken));

    private Task<HttpResponseMessage> SendAsync(Core.Auth.AuthResponse auth, HttpMethod method, string url) =>
        _client.SendAsync(Authed(method, url, auth.AccessToken));

    private async Task<Page<StationSummary>> SearchAsync(Core.Auth.AuthResponse auth, string query) =>
        await (await GetAsync(auth, $"/api/stations?{query}")).ReadAsync<Page<StationSummary>>();
}
