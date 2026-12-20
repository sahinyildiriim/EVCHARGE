using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EVCharge.Infrastructure.Data;

internal static class DriverLock
{
    /// <summary>
    /// A transaction that holds a per-driver lock for <paramref name="scope"/> until it ends, so one
    /// driver's bookings, sessions or cards change one request at a time. Checks such as "at most
    /// three upcoming appointments" then cannot be passed by two requests at once.
    /// </summary>
    public static async Task<IDbContextTransaction> BeginLockedAsync(
        this AppDbContext db, string scope, Guid userId, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockAsync(scope + ":" + userId, ct);
        return transaction;
    }

    /// <summary>
    /// Takes one more lock in the current transaction, such as one connector's, so that drivers
    /// booking or starting on the same socket go one at a time. Always taken after the driver's.
    /// </summary>
    public static Task LockAsync(this AppDbContext db, string key, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);

    public static string ConnectorKey(int connectorId) => "connector:" + connectorId;
}
