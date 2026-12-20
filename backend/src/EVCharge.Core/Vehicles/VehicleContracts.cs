using System.ComponentModel.DataAnnotations;
using EVCharge.Core.Entities;

namespace EVCharge.Core.Vehicles;

public static class VehicleRules
{
    /// <summary>Enough for a household; stops runaway clients.</summary>
    public const int MaxPerDriver = 10;
}

/// <summary>Adding a vehicle and changing one take the same fields.</summary>
public sealed record SaveVehicleRequest
{
    [Required(ErrorMessage = "Araç adı gerekli.")]
    [StringLength(60, ErrorMessage = "Araç adı en fazla 60 karakter olabilir.")]
    public string Name { get; init; } = string.Empty;

    [Range(5, 250, ErrorMessage = "Batarya kapasitesi 5 ile 250 kWh arasında olmalı.")]
    public decimal BatteryKwh { get; init; }

    [Required(ErrorMessage = "En az bir soket tipi seçin.")]
    [MinLength(1, ErrorMessage = "En az bir soket tipi seçin.")]
    public List<ConnectorType> ConnectorTypes { get; init; } = [];

    [Range(1, 43, ErrorMessage = "AC şarj gücü 1 ile 43 kW arasında olmalı.")]
    public decimal? MaxAcKw { get; init; }

    [Range(1, 400, ErrorMessage = "DC şarj gücü 1 ile 400 kW arasında olmalı.")]
    public decimal? MaxDcKw { get; init; }
}

public sealed record VehicleDto(
    int Id,
    string Name,
    decimal BatteryKwh,
    IReadOnlyList<ConnectorType> ConnectorTypes,
    decimal? MaxAcKw,
    decimal? MaxDcKw,
    bool IsDefault);

public interface IVehicleService
{
    /// <summary>The driver's vehicles, the default one first.</summary>
    Task<IReadOnlyList<VehicleDto>> ListAsync(Guid userId, CancellationToken ct);

    /// <summary>The first vehicle becomes the default.</summary>
    Task<VehicleDto> AddAsync(Guid userId, SaveVehicleRequest request, CancellationToken ct);
    Task<VehicleDto> UpdateAsync(Guid userId, int vehicleId, SaveVehicleRequest request, CancellationToken ct);

    /// <summary>Removing the default makes the oldest remaining vehicle the default.</summary>
    Task DeleteAsync(Guid userId, int vehicleId, CancellationToken ct);
    Task<VehicleDto> SetDefaultAsync(Guid userId, int vehicleId, CancellationToken ct);
}
