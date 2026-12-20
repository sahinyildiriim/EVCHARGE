using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Vehicles;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Infrastructure.Vehicles;

/// <summary>
/// A driver's vehicles. Every query is scoped to the driver, so another driver's vehicle is
/// simply "not found".
/// </summary>
public sealed class VehicleService(AppDbContext db, TimeProvider clock) : IVehicleService
{
    public async Task<IReadOnlyList<VehicleDto>> ListAsync(Guid userId, CancellationToken ct)
    {
        var vehicles = await db.Vehicles.AsNoTracking()
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.IsDefault)
            .ThenBy(v => v.CreatedAt)
            .ThenBy(v => v.Id)
            .ToListAsync(ct);
        return vehicles.Select(ToDto).ToList();
    }

    public async Task<VehicleDto> AddAsync(Guid userId, SaveVehicleRequest request, CancellationToken ct)
    {
        await using var transaction = await BeginForDriverAsync(userId, ct);

        var count = await db.Vehicles.CountAsync(v => v.UserId == userId, ct);
        if (count >= VehicleRules.MaxPerDriver)
        {
            throw new ConflictException(
                "vehicle_limit", $"En fazla {VehicleRules.MaxPerDriver} araç ekleyebilirsiniz.");
        }

        var vehicle = new Vehicle
        {
            UserId = userId,
            CreatedAt = clock.GetUtcNow(),
            IsDefault = count == 0,
        };
        Apply(vehicle, request);
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        return ToDto(vehicle);
    }

    public async Task<VehicleDto> UpdateAsync(Guid userId, int vehicleId, SaveVehicleRequest request, CancellationToken ct)
    {
        var vehicle = await FindAsync(userId, vehicleId, ct);
        Apply(vehicle, request);
        await db.SaveChangesAsync(ct);
        return ToDto(vehicle);
    }

    public async Task DeleteAsync(Guid userId, int vehicleId, CancellationToken ct)
    {
        await using var transaction = await BeginForDriverAsync(userId, ct);

        var vehicle = await FindAsync(userId, vehicleId, ct);
        db.Vehicles.Remove(vehicle);
        await db.SaveChangesAsync(ct);

        if (vehicle.IsDefault)
        {
            var next = await db.Vehicles
                .Where(v => v.UserId == userId)
                .OrderBy(v => v.CreatedAt)
                .ThenBy(v => v.Id)
                .FirstOrDefaultAsync(ct);
            if (next is not null)
            {
                next.IsDefault = true;
                await db.SaveChangesAsync(ct);
            }
        }

        await transaction.CommitAsync(ct);
    }

    public async Task<VehicleDto> SetDefaultAsync(Guid userId, int vehicleId, CancellationToken ct)
    {
        await using var transaction = await BeginForDriverAsync(userId, ct);

        var vehicle = await FindAsync(userId, vehicleId, ct);
        if (!vehicle.IsDefault)
        {
            // Clear the old default first: the database allows only one per driver.
            await db.Vehicles
                .Where(v => v.UserId == userId && v.IsDefault)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsDefault, false), ct);
            vehicle.IsDefault = true;
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return ToDto(vehicle);
    }

    /// <summary>
    /// A transaction holding a per-driver lock, so one driver's changes run one at a time:
    /// two vehicles added at once cannot both become the default or pass the limit together.
    /// </summary>
    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginForDriverAsync(
        Guid userId, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"vehicles:" + userId}, 0))", ct);
        return transaction;
    }

    private async Task<Vehicle> FindAsync(Guid userId, int vehicleId, CancellationToken ct) =>
        await db.Vehicles.SingleOrDefaultAsync(v => v.Id == vehicleId && v.UserId == userId, ct)
        ?? throw new NotFoundException("vehicle_not_found", "Araç bulunamadı.");

    private static void Apply(Vehicle vehicle, SaveVehicleRequest request)
    {
        vehicle.Name = request.Name.Trim();
        vehicle.BatteryKwh = request.BatteryKwh;
        vehicle.ConnectorTypes = request.ConnectorTypes.Distinct().Order().ToList();
        vehicle.MaxAcKw = request.MaxAcKw;
        vehicle.MaxDcKw = request.MaxDcKw;
    }

    private static VehicleDto ToDto(Vehicle v) => new(
        v.Id, v.Name, v.BatteryKwh, v.ConnectorTypes, v.MaxAcKw, v.MaxDcKw, v.IsDefault);
}
