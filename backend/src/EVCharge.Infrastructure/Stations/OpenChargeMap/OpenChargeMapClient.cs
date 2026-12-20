using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace EVCharge.Infrastructure.Stations.OpenChargeMap;

/// <summary>Reads charge points from the Open Charge Map API (https://openchargemap.org).</summary>
public sealed class OpenChargeMapClient(HttpClient http, IOptions<OpenChargeMapOptions> options)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Every charge point around the configured centre, with full (non-compact) details.</summary>
    public async Task<IReadOnlyList<OcmPoi>> FetchAsync(CancellationToken ct)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.ApiKey))
        {
            throw new InvalidOperationException(
                "OpenChargeMap:ApiKey is not set. Add it with 'dotnet user-secrets' (see backend/README.md).");
        }

        var url = string.Create(CultureInfo.InvariantCulture,
            $"poi/?output=json&countrycode={o.CountryCode}&latitude={o.CenterLatitude}&longitude={o.CenterLongitude}"
            + $"&distance={o.RadiusKm}&distanceunit=KM&maxresults={o.MaxResults}&compact=false&verbose=false");

        // The key travels in a header, so it never shows up in URLs or request logs.
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-API-Key", o.ApiKey);

        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            throw new InvalidOperationException(
                "Open Charge Map refused the API key. Check OpenChargeMap:ApiKey in user-secrets.");
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<OcmPoi>>(Json, ct) ?? [];
    }
}

// The parts of Open Charge Map's POI format the import uses. Unknown fields are ignored.

public sealed record OcmPoi(
    int ID,
    OcmAddress? AddressInfo,
    OcmOperator? OperatorInfo,
    OcmUsageType? UsageType,
    OcmStatusType? StatusType,
    OcmDataProvider? DataProvider,
    List<OcmConnection>? Connections);

public sealed record OcmAddress(
    string? Title,
    string? AddressLine1,
    string? AddressLine2,
    string? Town,
    string? StateOrProvince,
    double Latitude,
    double Longitude);

public sealed record OcmOperator(int ID, string? Title);

public sealed record OcmUsageType(int ID, string? Title, bool? IsMembershipRequired, bool? IsAccessKeyRequired);

public sealed record OcmStatusType(int ID, string? Title, bool? IsOperational);

public sealed record OcmDataProvider(int ID, string? Title, string? License);

public sealed record OcmConnection(
    int ID,
    int? ConnectionTypeID,
    OcmConnectionType? ConnectionType,
    double? PowerKW,
    int? Amps,
    int? Voltage,
    int? CurrentTypeID,
    int? Quantity,
    OcmStatusType? StatusType);

public sealed record OcmConnectionType(int ID, string? Title);
