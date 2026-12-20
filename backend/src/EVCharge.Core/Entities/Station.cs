namespace EVCharge.Core.Entities;

/// <summary>A charging location with one or more connectors (sockets).</summary>
public class Station
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? City { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public StationUsage Usage { get; set; } = StationUsage.Public;

    /// <summary>Charges from renewable energy. Imported data does not say, so operators set it.</summary>
    public bool IsGreen { get; set; }

    /// <summary>Hidden from drivers: closed, removed at the source, or switched off by an operator.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>The business that runs it on the platform; null until an operator claims it.</summary>
    public int? OperatorId { get; set; }
    public Operator? Operator { get; set; }

    /// <summary>The charging network it belongs to in the real world, e.g. "ZES", as the source names it.</summary>
    public string? NetworkName { get; set; }

    public StationSource Source { get; set; } = StationSource.Manual;

    /// <summary>The station's id at <see cref="Source"/>, for updating it on the next import.</summary>
    public string? ExternalId { get; set; }

    /// <summary>Who the data comes from and under which license; shown to drivers as attribution.</summary>
    public string? DataProvider { get; set; }
    public string? DataLicense { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<Connector> Connectors { get; set; } = [];
    public List<FavoriteStation> Favorites { get; set; } = [];
}

/// <summary>One socket of a station: what a vehicle plugs into and an appointment books.</summary>
public class Connector
{
    public int Id { get; set; }
    public int StationId { get; set; }
    public Station? Station { get; set; }

    public ConnectorType Type { get; set; }
    public decimal PowerKw { get; set; }
    public decimal PricePerKwh { get; set; }
    public ConnectorStatus Status { get; set; } = ConnectorStatus.Available;

    /// <summary>The connection's id at the station's source, for updating it on the next import.</summary>
    public string? ExternalId { get; set; }
}

public class FavoriteStation
{
    public Guid UserId { get; set; }
    public int StationId { get; set; }
    public Station? Station { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public enum ConnectorType
{
    /// <summary>AC, up to 22 kW: the common European wall-box socket.</summary>
    Type2,

    /// <summary>DC fast charging (Combined Charging System, Type 2 based).</summary>
    Ccs2,

    /// <summary>DC fast charging, mostly older Japanese cars.</summary>
    Chademo,
}

public enum CurrentType
{
    AC,
    DC,
}

public enum ConnectorStatus
{
    Available,

    /// <summary>Broken or switched off: cannot be booked.</summary>
    OutOfService,
}

public enum StationUsage
{
    Public,

    /// <summary>Customers, staff or members only.</summary>
    Restricted,
}

public enum StationSource
{
    Manual,
    OpenChargeMap,
}

public static class ConnectorTypes
{
    public static CurrentType CurrentOf(ConnectorType type) =>
        type == ConnectorType.Type2 ? CurrentType.AC : CurrentType.DC;
}
