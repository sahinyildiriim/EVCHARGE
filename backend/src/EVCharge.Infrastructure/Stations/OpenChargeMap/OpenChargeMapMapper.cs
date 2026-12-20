using EVCharge.Core.Entities;

namespace EVCharge.Infrastructure.Stations.OpenChargeMap;

/// <summary>A charge point as the import understands it, before it is matched to our rows.</summary>
public sealed record MappedStation(
    string ExternalId,
    string Name,
    string Address,
    string? City,
    double Latitude,
    double Longitude,
    StationUsage Usage,
    bool IsOperational,
    string? NetworkName,
    string DataProvider,
    string? DataLicense,
    IReadOnlyList<MappedConnector> Connectors);

public sealed record MappedConnector(string ExternalId, ConnectorType Type, decimal PowerKw, bool IsOperational);

/// <summary>Turns Open Charge Map's vocabulary into ours.</summary>
public static class OpenChargeMapMapper
{
    // Open Charge Map reference ids (GET /v3/referencedata): connection and usage types.
    private static readonly Dictionary<int, ConnectorType> ConnectionTypes = new()
    {
        [25] = ConnectorType.Type2,   // Type 2 (Socket Only)
        [1036] = ConnectorType.Type2, // Type 2 (Tethered Connector)
        [33] = ConnectorType.Ccs2,    // CCS (Type 2)
        [2] = ConnectorType.Chademo,  // CHAdeMO
    };

    private static readonly HashSet<int> RestrictedUsageTypes = [2, 3, 6]; // the "Private ..." ones
    private const int UnknownOperatorId = 1;
    private const int StatusPlanned = 150;
    private const int StatusRemoved = 200;

    /// <summary>One connection can stand for several identical sockets; at most this many are kept.</summary>
    private const int MaxSocketsPerConnection = 8;

    /// <summary>Null when the charge point has nothing a driver could book here.</summary>
    public static MappedStation? Map(OcmPoi poi, string city)
    {
        var address = poi.AddressInfo;
        if (address is null || poi.StatusType?.ID is StatusPlanned or StatusRemoved)
        {
            return null;
        }

        var connectors = new List<MappedConnector>();
        foreach (var connection in poi.Connections ?? [])
        {
            if (TypeOf(connection) is not { } type)
            {
                continue;
            }

            var power = PowerOf(connection, type);
            var operational = connection.StatusType?.IsOperational != false;
            var count = Math.Clamp(connection.Quantity ?? 1, 1, MaxSocketsPerConnection);
            for (var n = 1; n <= count; n++)
            {
                var id = count == 1 ? $"{connection.ID}" : $"{connection.ID}-{n}";
                connectors.Add(new MappedConnector(id, type, power, operational));
            }
        }

        if (connectors.Count == 0)
        {
            return null;
        }

        return new MappedStation(
            ExternalId: poi.ID.ToString(),
            Name: Clean(address.Title) ?? "Şarj istasyonu",
            Address: AddressOf(address),
            City: city,
            Latitude: address.Latitude,
            Longitude: address.Longitude,
            Usage: UsageOf(poi.UsageType),
            IsOperational: poi.StatusType?.IsOperational != false,
            NetworkName: NetworkOf(poi.OperatorInfo),
            DataProvider: Clean(poi.DataProvider?.Title) ?? "Open Charge Map",
            DataLicense: Clean(poi.DataProvider?.License) ?? "CC BY 4.0",
            Connectors: connectors);
    }

    private static ConnectorType? TypeOf(OcmConnection connection)
    {
        if (connection.ConnectionTypeID is { } id && ConnectionTypes.TryGetValue(id, out var known))
        {
            return known;
        }

        // Unknown ids: fall back on the name. Type 1, Schuko, Tesla and the like are not offered.
        var title = connection.ConnectionType?.Title ?? string.Empty;
        if (title.Contains("CCS", StringComparison.OrdinalIgnoreCase))
        {
            return title.Contains("Type 2", StringComparison.OrdinalIgnoreCase) ? ConnectorType.Ccs2 : null;
        }

        if (title.Contains("CHAdeMO", StringComparison.OrdinalIgnoreCase))
        {
            return ConnectorType.Chademo;
        }

        return title.Contains("Type 2", StringComparison.OrdinalIgnoreCase) ? ConnectorType.Type2 : null;
    }

    private static decimal PowerOf(OcmConnection connection, ConnectorType type)
    {
        double? kw = connection.PowerKW is > 0 ? connection.PowerKW
            : connection is { Amps: > 0, Voltage: > 0 } ? connection.Amps * connection.Voltage / 1000.0
            : null;

        // When the source does not say: the usual output for that socket in Turkey.
        var power = kw ?? (type == ConnectorType.Type2 ? 22 : 60);
        if (type == ConnectorType.Type2)
        {
            power = Math.Min(power, 43);
        }

        return Math.Round((decimal)Math.Clamp(power, 1, 1000), 1);
    }

    private static StationUsage UsageOf(OcmUsageType? usage) =>
        usage is not null && (RestrictedUsageTypes.Contains(usage.ID)
            || (usage.Title?.StartsWith("Private", StringComparison.OrdinalIgnoreCase) ?? false))
            ? StationUsage.Restricted
            : StationUsage.Public;

    private static string? NetworkOf(OcmOperator? op) =>
        op is null || op.ID == UnknownOperatorId || Clean(op.Title) is not { } title || title.StartsWith('(')
            ? null
            : title;

    private static string AddressOf(OcmAddress address)
    {
        var parts = new[] { address.AddressLine1, address.AddressLine2, address.Town, address.StateOrProvince }
            .Select(Clean)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var joined = string.Join(", ", parts);
        return Truncate(joined.Length > 0 ? joined : "Adres bilgisi yok", 400);
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Truncate(value.Trim(), 200);

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
