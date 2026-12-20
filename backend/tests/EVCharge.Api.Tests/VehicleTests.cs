using System.Net;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Auth;
using EVCharge.Core.Entities;
using EVCharge.Core.Vehicles;
using static EVCharge.Api.Tests.Infrastructure.ApiClient;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class VehicleTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static object Tesla(string name = "Tesla Model 3") => new
    {
        name,
        batteryKwh = 60,
        connectorTypes = new[] { "ccs2", "type2" },
        maxAcKw = 11,
        maxDcKw = 170,
    };

    [Fact]
    public async Task The_first_vehicle_becomes_the_default()
    {
        var auth = await _client.RegisterAsync();

        var first = await AddAsync(auth, Tesla("  İlk araç  "));
        var second = await AddAsync(auth, Tesla("İkinci araç"));

        Assert.True(first.IsDefault);
        Assert.False(second.IsDefault);
        Assert.Equal("İlk araç", first.Name);
        Assert.Equal([ConnectorType.Type2, ConnectorType.Ccs2], first.ConnectorTypes);
        Assert.Equal((60m, 11m, 170m), (first.BatteryKwh, first.MaxAcKw!.Value, first.MaxDcKw!.Value));
    }

    [Fact]
    public async Task Setting_a_default_moves_it_and_lists_it_first()
    {
        var auth = await _client.RegisterAsync();
        await AddAsync(auth, Tesla("A"));
        var b = await AddAsync(auth, Tesla("B"));

        var updated = await (await SendAsync(auth, HttpMethod.Post, $"/api/vehicles/{b.Id}/default")).ReadAsync<VehicleDto>();
        var list = await ListAsync(auth);

        Assert.True(updated.IsDefault);
        Assert.Equal(["B", "A"], list.Select(v => v.Name));
        Assert.Single(list, v => v.IsDefault);
    }

    [Fact]
    public async Task Deleting_the_default_hands_it_to_the_oldest_remaining_vehicle()
    {
        var auth = await _client.RegisterAsync();
        var a = await AddAsync(auth, Tesla("A"));
        await AddAsync(auth, Tesla("B"));
        await AddAsync(auth, Tesla("C"));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(auth, HttpMethod.Delete, $"/api/vehicles/{a.Id}")).StatusCode);

        var list = await ListAsync(auth);
        Assert.Equal(["B", "C"], list.Select(v => v.Name));
        Assert.True(list[0].IsDefault);
    }

    [Fact]
    public async Task Update_changes_the_vehicle()
    {
        var auth = await _client.RegisterAsync();
        var vehicle = await AddAsync(auth, Tesla());

        var updated = await (await SendAsync(auth, HttpMethod.Put, $"/api/vehicles/{vehicle.Id}", new
        {
            name = "Renault Zoe",
            batteryKwh = 52,
            connectorTypes = new[] { "type2" },
        })).ReadAsync<VehicleDto>();

        Assert.Equal(("Renault Zoe", 52m), (updated.Name, updated.BatteryKwh));
        Assert.Equal([ConnectorType.Type2], updated.ConnectorTypes);
        Assert.Null(updated.MaxDcKw);
        Assert.True(updated.IsDefault);
    }

    [Fact]
    public async Task Another_drivers_vehicle_cannot_be_seen_or_touched()
    {
        var owner = await _client.RegisterAsync();
        var vehicle = await AddAsync(owner, Tesla());
        var intruder = await _client.RegisterAsync();

        Assert.Empty(await ListAsync(intruder));
        await (await SendAsync(intruder, HttpMethod.Put, $"/api/vehicles/{vehicle.Id}", Tesla("Benim artık")))
            .ProblemAsync(HttpStatusCode.NotFound, "vehicle_not_found");
        await (await SendAsync(intruder, HttpMethod.Post, $"/api/vehicles/{vehicle.Id}/default"))
            .ProblemAsync(HttpStatusCode.NotFound, "vehicle_not_found");
        await (await SendAsync(intruder, HttpMethod.Delete, $"/api/vehicles/{vehicle.Id}"))
            .ProblemAsync(HttpStatusCode.NotFound, "vehicle_not_found");

        Assert.Equal("Tesla Model 3", (await ListAsync(owner)).Single().Name);
    }

    [Fact]
    public async Task Invalid_vehicles_are_refused_field_by_field()
    {
        var auth = await _client.RegisterAsync();

        var response = await SendAsync(auth, HttpMethod.Post, "/api/vehicles", new
        {
            name = "",
            batteryKwh = 1000,
            connectorTypes = Array.Empty<string>(),
        });

        var errors = (await response.ProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("batteryKwh", out _));
        Assert.True(errors.TryGetProperty("connectorTypes", out _));
    }

    [Fact]
    public async Task A_driver_can_have_at_most_ten_vehicles()
    {
        var auth = await _client.RegisterAsync();
        for (var n = 1; n <= VehicleRules.MaxPerDriver; n++)
        {
            await AddAsync(auth, Tesla($"Araç {n}"));
        }

        await (await SendAsync(auth, HttpMethod.Post, "/api/vehicles", Tesla("Bir fazlası")))
            .ProblemAsync(HttpStatusCode.Conflict, "vehicle_limit");
    }

    [Fact]
    public async Task Vehicles_added_at_the_same_time_still_get_exactly_one_default()
    {
        var auth = await _client.RegisterAsync();

        var responses = await Task.WhenAll(Enumerable.Range(1, 5)
            .Select(n => SendAsync(auth, HttpMethod.Post, "/api/vehicles", Tesla($"Araç {n}"))));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var list = await ListAsync(auth);
        Assert.Equal(5, list.Count);
        Assert.Single(list, v => v.IsDefault);
    }

    private Task<HttpResponseMessage> SendAsync(AuthResponse auth, HttpMethod method, string url, object? body = null) =>
        _client.SendAsync(Authed(method, url, auth.AccessToken, body));

    private async Task<VehicleDto> AddAsync(AuthResponse auth, object body) =>
        await (await SendAsync(auth, HttpMethod.Post, "/api/vehicles", body)).ReadAsync<VehicleDto>(HttpStatusCode.Created);

    private async Task<List<VehicleDto>> ListAsync(AuthResponse auth) =>
        await (await SendAsync(auth, HttpMethod.Get, "/api/vehicles")).ReadAsync<List<VehicleDto>>();
}
