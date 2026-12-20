namespace EVCharge.Core.Entities;

/// <summary>A driver's electric vehicle. Its connectors decide which sockets it can book.</summary>
public class Vehicle
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Usable battery capacity; caps the energy a simulated session can deliver.</summary>
    public decimal BatteryKwh { get; set; }

    public List<ConnectorType> ConnectorTypes { get; set; } = [];

    /// <summary>The most the car takes on AC and DC; null when the driver did not say.</summary>
    public decimal? MaxAcKw { get; set; }
    public decimal? MaxDcKw { get; set; }

    /// <summary>Preselected when booking. Each driver with vehicles has exactly one.</summary>
    public bool IsDefault { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
