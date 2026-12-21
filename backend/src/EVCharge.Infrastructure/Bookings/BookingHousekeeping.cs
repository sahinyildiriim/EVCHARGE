using EVCharge.Core.Bookings;
using EVCharge.Core.Entities;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EVCharge.Infrastructure.Bookings;

public sealed class BookingHousekeeping(
    AppDbContext db,
    ChargingSessionService sessions,
    IOptions<BookingOptions> options,
    TimeProvider clock) : IBookingHousekeeping
{
    public async Task<HousekeepingResult> RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var noShows = await ExpireNoShowsAsync(db, now, options.Value, ct);

        // Few sessions are active at once, so the due check runs here rather than in SQL.
        var active = await db.ChargingSessions.AsNoTracking()
            .Where(s => s.Status == ChargingSessionStatus.Active)
            .Select(s => new { s.Id, s.UserId })
            .ToListAsync(ct);

        var stopped = 0;
        foreach (var session in active)
        {
            if (await sessions.StopIfDueAsync(session.UserId, session.Id, ct))
            {
                stopped++;
            }
        }

        // Completed but not paid: the API stopped between the two steps, or the driver did not
        // pay within the payment window and the amount comes out of the hold.
        var settleBefore = now.AddMinutes(-1);
        var windowClosedBefore = now.AddMinutes(-options.Value.PaymentWindowMinutes);
        var pending = await db.ChargingSessions.AsNoTracking()
            .Where(s => s.Status == ChargingSessionStatus.Completed
                && ((s.PaymentStatus == SessionPaymentStatus.Pending && s.EndedAt < settleBefore)
                    || ((s.PaymentStatus == SessionPaymentStatus.AwaitingPayment || s.PaymentStatus == SessionPaymentStatus.Failed)
                        && s.HoldStatus == HoldStatus.Held && s.EndedAt <= windowClosedBefore)))
            .Select(s => new { s.Id, s.UserId })
            .ToListAsync(ct);
        var settled = 0;
        foreach (var session in pending)
        {
            if (await sessions.SettleIfUnpaidAsync(session.UserId, session.Id, ct))
            {
                settled++;
            }
        }

        return new HousekeepingResult(noShows, stopped, settled);
    }

    /// <summary>
    /// Confirmed appointments with no session by the end of the grace period become no-shows,
    /// freeing the connector. The fee is not refunded. Also run before every booking and start,
    /// so a stale appointment never blocks a socket even between housekeeping runs.
    /// </summary>
    internal static Task<int> ExpireNoShowsAsync(AppDbContext db, DateTimeOffset now, BookingOptions rules, CancellationToken ct)
    {
        var cutoff = now.AddMinutes(-rules.NoShowGraceMinutes);
        return db.Appointments
            .Where(a => a.Status == AppointmentStatus.Confirmed && a.StartsAt <= cutoff)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, AppointmentStatus.NoShow), ct);
    }
}

/// <summary>Runs <see cref="IBookingHousekeeping"/> every minute (Booking:HousekeepingIntervalSeconds).</summary>
public sealed class BookingHousekeepingWorker(
    IServiceScopeFactory scopes,
    IOptions<BookingOptions> options,
    ILogger<BookingHousekeepingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, options.Value.HousekeepingIntervalSeconds)));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<IBookingHousekeeping>().RunAsync(stoppingToken);
                if (result.NoShows > 0 || result.SessionsStopped > 0 || result.PaymentsSettled > 0)
                {
                    logger.LogInformation("Housekeeping: {NoShows} no-shows, {Stopped} sessions stopped, {Settled} payments settled",
                        result.NoShows, result.SessionsStopped, result.PaymentsSettled);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A failed round (e.g. the database restarting) is retried on the next tick.
                logger.LogError(ex, "Booking housekeeping failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
