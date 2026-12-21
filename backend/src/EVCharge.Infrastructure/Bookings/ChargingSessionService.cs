using EVCharge.Core.Bookings;
using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Stations;
using EVCharge.Infrastructure.Campaigns;
using EVCharge.Infrastructure.Data;
using EVCharge.Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace EVCharge.Infrastructure.Bookings;

/// <summary>
/// Simulated charging: nothing talks to a charger. The energy is the elapsed time at the agreed
/// power, capped at the battery. Starting holds the most the charge can cost on the card
/// (pre-authorisation). Stopping works out the real amount and the session awaits payment: the
/// driver pays with a card of their choice, or after Booking:PaymentWindowMinutes the amount is
/// taken from the hold and the rest released.
/// </summary>
public sealed class ChargingSessionService(
    AppDbContext db,
    PaymentRecorder payments,
    IOptions<BookingOptions> options,
    TimeProvider clock,
    ILogger<ChargingSessionService> logger) : IChargingSessionService
{
    private BookingOptions Rules => options.Value;

    public async Task<SessionDto> StartAsync(Guid userId, StartSessionRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        var connector = await db.Connectors.Include(c => c.Station)
            .SingleOrDefaultAsync(c => c.Id == request.ConnectorId && c.Station!.IsActive, ct)
            ?? throw new NotFoundException("connector_not_found", "Soket bulunamadı.");
        if (connector.Status != ConnectorStatus.Available)
        {
            throw new ConflictException("connector_out_of_service", "Bu soket şu anda hizmet dışı.");
        }

        var vehicle = await db.Vehicles.AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == request.VehicleId && v.UserId == userId, ct)
            ?? throw new NotFoundException("vehicle_not_found", "Araç bulunamadı.");
        if (!vehicle.ConnectorTypes.Contains(connector.Type))
        {
            throw ValidationFailedException.ForField(
                "vehicle_incompatible", "connectorId", "Aracınız bu soket tipini desteklemiyor.");
        }

        var card = await payments.ResolveCardAsync(userId, request.CardId, ct);

        await using var transaction = await db.BeginLockedAsync("bookings", userId, ct);
        await db.LockAsync(DriverLock.ConnectorKey(connector.Id), ct);
        await BookingHousekeeping.ExpireNoShowsAsync(db, now, Rules, ct);

        if (await db.ChargingSessions.AnyAsync(s => s.UserId == userId && s.Status == ChargingSessionStatus.Active, ct))
        {
            throw new ConflictException("session_already_active", "Zaten devam eden bir şarjınız var.");
        }

        if (await db.ChargingSessions.AnyAsync(s => s.ConnectorId == connector.Id && s.Status == ChargingSessionStatus.Active, ct))
        {
            throw ConnectorBusy();
        }

        // The driver's own appointment on this socket, if it is time for it...
        var earliest = now.AddMinutes(Rules.EarlyStartMinutes);
        var latest = now.AddMinutes(-Rules.NoShowGraceMinutes);
        var appointment = await db.Appointments.SingleOrDefaultAsync(a =>
            a.UserId == userId && a.ConnectorId == connector.Id && a.Status == AppointmentStatus.Confirmed
            && a.StartsAt <= earliest && a.StartsAt > latest, ct);

        // ...otherwise a walk-in, which must not run into someone's booking.
        if (appointment is null)
        {
            if (!Rules.AllowWalkIn)
            {
                throw new ConflictException("appointment_required",
                    "Şarj için bu sokete randevu almalısınız. Randevunuz varsa başlangıçtan en fazla "
                    + $"{Rules.EarlyStartMinutes} dakika önce şarjı başlatabilirsiniz.");
            }

            var freeUntil = now.AddMinutes(Rules.WalkInFreeMinutes);
            if (await db.Appointments.AnyAsync(a => a.ConnectorId == connector.Id
                    && a.Status == AppointmentStatus.Confirmed && a.StartsAt < freeUntil && a.EndsAt > now, ct))
            {
                throw new ConflictException("connector_reserved",
                    "Bu soket yakında bir randevu için ayrılmış. Başka bir soket seçin ya da randevu alın.");
            }
        }
        else
        {
            appointment.Status = AppointmentStatus.Fulfilled;
        }

        var carLimit = ConnectorTypes.CurrentOf(connector.Type) == CurrentType.AC ? vehicle.MaxAcKw : vehicle.MaxDcKw;
        var session = new ChargingSession
        {
            UserId = userId,
            StationId = connector.StationId,
            ConnectorId = connector.Id,
            AppointmentId = appointment?.Id,
            VehicleId = vehicle.Id,
            VehicleName = vehicle.Name,
            PowerKw = Math.Round(carLimit is { } limit ? Math.Min(limit, connector.PowerKw) : connector.PowerKw, 1),
            MaxEnergyKwh = vehicle.BatteryKwh,
            PricePerKwh = connector.PricePerKwh,
            CardId = card.Id,
            StartedAt = now,
        };
        // The most this charge can cost: the full battery at this price. Without the hold, no charge.
        var hold = ChargingMath.Amount(session.MaxEnergyKwh, session.PricePerKwh);
        if (hold > 0)
        {
            var authorized = await payments.AuthorizeAsync(
                userId, card, hold, $"Şarj · {connector.Station!.Name}",
                orderId: $"hold-{userId:N}-{now.ToUnixTimeMilliseconds()}", ct);
            if (!authorized.Succeeded || authorized.Reference is null)
            {
                throw new PaymentFailedException("payment_declined",
                    $"Şarj için kartınızda ön provizyon alınamadı. {authorized.FailureReason}".Trim());
            }

            session.HoldReference = authorized.Reference;
            session.HoldAmount = hold;
            session.HoldStatus = HoldStatus.Held;
        }

        db.ChargingSessions.Add(session);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex)
        {
            // The hold is on the card but the session did not stick: let the money go.
            if (session.HoldReference is { } reference && !await payments.ReleaseAsync(reference, CancellationToken.None))
            {
                logger.LogError("Hold {Reference} of a session that was not saved could not be released", reference);
            }

            if (ex is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } })
            {
                throw ConnectorBusy();
            }

            throw;
        }

        logger.LogInformation("Session {SessionId} started on connector {ConnectorId}", session.Id, connector.Id);
        return ToDto(session, connector.Station!.Name, connector.Type, now);
    }

    public async Task<SessionDto> StopAsync(Guid userId, int sessionId, CancellationToken ct)
    {
        ChargingSession session;
        await using (var transaction = await db.BeginLockedAsync("bookings", userId, ct))
        {
            session = await FindAsync(userId, sessionId, ct);
            if (session.Status != ChargingSessionStatus.Active)
            {
                throw new ConflictException("session_not_active", "Bu şarj zaten sona ermiş.");
            }

            var now = clock.GetUtcNow();
            var dueAt = DueAt(session);
            await CompleteAsync(session, dueAt < now ? dueAt : now, ct);
            await transaction.CommitAsync(ct);
        }

        await SettleIfFreeAsync(session, ct);
        return ToDto(session, clock.GetUtcNow());
    }

    /// <summary>Stops a session that filled the battery or ran too long; false if it is not due or not active.</summary>
    internal async Task<bool> StopIfDueAsync(Guid userId, int sessionId, CancellationToken ct)
    {
        ChargingSession? session;
        await using (var transaction = await db.BeginLockedAsync("bookings", userId, ct))
        {
            session = await db.ChargingSessions.Include(s => s.Station)
                .SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);
            if (session is not { Status: ChargingSessionStatus.Active } || DueAt(session) > clock.GetUtcNow())
            {
                return false;
            }

            await CompleteAsync(session, DueAt(session), ct);
            await transaction.CommitAsync(ct);
        }

        await SettleIfFreeAsync(session, ct);
        logger.LogInformation("Session {SessionId} stopped automatically", session.Id);
        return true;
    }

    /// <summary>
    /// Takes the payment of a completed session nobody paid: one interrupted between completing
    /// and paying (e.g. the API restarted), or one the driver left unpaid past the payment window,
    /// which is taken from its hold. False when there is nothing to settle (yet).
    /// </summary>
    internal async Task<bool> SettleIfUnpaidAsync(Guid userId, int sessionId, CancellationToken ct)
    {
        await using var transaction = await db.BeginLockedAsync("bookings", userId, ct);
        var session = await db.ChargingSessions.Include(s => s.Station)
            .SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);
        if (session is not { Status: ChargingSessionStatus.Completed } || !SettlesOnItsOwn(session, clock.GetUtcNow()))
        {
            return false;
        }

        await SettleAsync(session, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>Whether housekeeping should take the payment of this completed session now.</summary>
    private bool SettlesOnItsOwn(ChargingSession session, DateTimeOffset now) => session.PaymentStatus switch
    {
        SessionPaymentStatus.Pending => true,
        // Unpaid, or a card the driver picked was declined, but the hold is still there.
        SessionPaymentStatus.AwaitingPayment or SessionPaymentStatus.Failed =>
            session.HoldStatus == HoldStatus.Held
            && session.EndedAt <= now.AddMinutes(-Rules.PaymentWindowMinutes),
        _ => false,
    };

    public async Task<SessionDto> PayAsync(Guid userId, int sessionId, int? cardId, CancellationToken ct)
    {
        var card = await payments.ResolveCardAsync(userId, cardId, ct);

        await using var transaction = await db.BeginLockedAsync("bookings", userId, ct);
        var session = await FindAsync(userId, sessionId, ct);
        if (session.Status != ChargingSessionStatus.Completed
            || session.PaymentStatus is not (SessionPaymentStatus.AwaitingPayment or SessionPaymentStatus.Failed))
        {
            throw new ConflictException("nothing_to_pay", "Bu şarj için bekleyen bir ödeme yok.");
        }

        if (session.HoldStatus == HoldStatus.Held && session.CardId == card.Id)
        {
            // The card the charge started with: the amount comes out of its hold.
            await SettleAsync(session, ct);
        }
        else
        {
            await ChargeAsync(session, card, ct);
            if (session.PaymentStatus == SessionPaymentStatus.Paid)
            {
                session.CardId = card.Id;

                // Paid another way: the hold must not stay on the first card.
                if ((session.HoldStatus is HoldStatus.Held or HoldStatus.CaptureFailed)
                    && session.HoldReference is { } reference
                    && await payments.ReleaseAsync(reference, ct))
                {
                    session.HoldStatus = HoldStatus.Released;
                }
            }

            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return ToDto(session, clock.GetUtcNow());
    }

    public async Task<SessionDto> GetAsync(Guid userId, int sessionId, CancellationToken ct) =>
        ToDto(await FindAsync(userId, sessionId, ct), clock.GetUtcNow());

    public async Task<SessionDto?> GetActiveAsync(Guid userId, CancellationToken ct)
    {
        var session = await db.ChargingSessions.AsNoTracking()
            .Include(s => s.Station).Include(s => s.Connector)
            .SingleOrDefaultAsync(s => s.UserId == userId && s.Status == ChargingSessionStatus.Active, ct);
        return session is null ? null : ToDto(session, clock.GetUtcNow());
    }

    public async Task<IReadOnlyList<SessionDto>> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var sessions = await db.ChargingSessions.AsNoTracking()
            .Include(s => s.Station).Include(s => s.Connector)
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.Id)
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        var now = clock.GetUtcNow();
        return sessions.Select(s => ToDto(s, now)).ToList();
    }

    /// <summary>Ends the session and works out what it costs; the payment follows in <see cref="SettleAsync"/>.</summary>
    private async Task CompleteAsync(ChargingSession session, DateTimeOffset endedAt, CancellationToken ct)
    {
        session.Status = ChargingSessionStatus.Completed;
        session.EndedAt = endedAt;
        session.EnergyKwh = ChargingMath.EnergyKwh(session.PowerKw, endedAt - session.StartedAt, session.MaxEnergyKwh);
        session.GrossAmount = ChargingMath.Amount(session.EnergyKwh.Value, session.PricePerKwh);
        var (discount, code) = await CampaignService.ApplyBestAsync(db, session, session.GrossAmount.Value, endedAt, ct);
        session.DiscountAmount = discount;
        session.CampaignCode = code;
        session.Amount = session.GrossAmount - discount;
        // Nothing to pay is settled at once; otherwise the driver picks the card and pays.
        session.PaymentStatus = session.Amount == 0 ? SessionPaymentStatus.Pending : SessionPaymentStatus.AwaitingPayment;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Closes a session that cost nothing: the hold is released and it counts as paid.</summary>
    private async Task SettleIfFreeAsync(ChargingSession session, CancellationToken ct)
    {
        if (session.PaymentStatus == SessionPaymentStatus.Pending)
        {
            await SettleAsync(session, ct);
        }
    }

    /// <summary>
    /// Takes the amount of a completed session: from the hold when there is one (the rest is
    /// released), otherwise from the card. Runs after the completion is saved, so a failure here
    /// leaves the session unpaid for housekeeping to settle rather than undoing the stop.
    /// </summary>
    private async Task SettleAsync(ChargingSession session, CancellationToken ct)
    {
        var amount = session.Amount ?? 0;
        if (session.HoldStatus == HoldStatus.Held && session.HoldReference is { } reference)
        {
            if (amount == 0)
            {
                if (!await payments.ReleaseAsync(reference, ct))
                {
                    logger.LogWarning("Hold {Reference} of session {SessionId} could not be released", reference, session.Id);
                }

                session.HoldStatus = HoldStatus.Released;
                session.PaymentStatus = SessionPaymentStatus.Paid;
            }
            else
            {
                var card = session.CardId is { } id ? await db.PaymentCards.SingleOrDefaultAsync(c => c.Id == id, ct) : null;
                var payment = await payments.CaptureAsync(
                    session.UserId, reference, amount, await DescriptionAsync(session, ct), card, session.Id, ct);
                payment.DiscountAmount = session.DiscountAmount ?? 0;
                payment.CampaignCode = session.CampaignCode;
                var captured = payment.Status == PaymentStatus.Succeeded;
                session.HoldStatus = captured ? HoldStatus.Captured : HoldStatus.CaptureFailed;
                session.PaymentStatus = captured ? SessionPaymentStatus.Paid : SessionPaymentStatus.Failed;
            }
        }
        else if (amount == 0)
        {
            session.PaymentStatus = SessionPaymentStatus.Paid;
        }
        else
        {
            // No hold (a session from before holds existed): charge the card directly.
            var card = session.CardId is { } id
                ? await db.PaymentCards.SingleOrDefaultAsync(c => c.Id == id && c.UserId == session.UserId, ct)
                : null;
            if (card is null)
            {
                session.PaymentStatus = SessionPaymentStatus.Failed;
            }
            else
            {
                await ChargeAsync(session, card, ct);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task ChargeAsync(ChargingSession session, PaymentCard card, CancellationToken ct)
    {
        // Each attempt is its own order at the provider.
        var attempt = await db.Payments.CountAsync(p => p.SessionId == session.Id, ct) + 1;
        var payment = await payments.ChargeAsync(
            session.UserId, card, PaymentKind.Charging, session.Amount!.Value,
            await DescriptionAsync(session, ct),
            orderId: $"session-{session.Id}-charge-{attempt}",
            appointmentId: null, sessionId: session.Id, ct);
        payment.DiscountAmount = session.DiscountAmount ?? 0;
        payment.CampaignCode = session.CampaignCode;
        session.PaymentStatus = payment.Status == PaymentStatus.Succeeded
            ? SessionPaymentStatus.Paid
            : SessionPaymentStatus.Failed;
    }

    private async Task<string> DescriptionAsync(ChargingSession session, CancellationToken ct) =>
        "Şarj · " + (session.Station?.Name
            ?? await db.Stations.Where(s => s.Id == session.StationId).Select(s => s.Name).SingleAsync(ct));

    /// <summary>When the session stops on its own: the battery is full, or the time limit is reached.</summary>
    private DateTimeOffset DueAt(ChargingSession session)
    {
        var toFull = ChargingMath.TimeToFull(session.PowerKw, session.MaxEnergyKwh);
        var cap = TimeSpan.FromHours(Rules.MaxSessionHours);
        return session.StartedAt + (toFull < cap ? toFull : cap);
    }

    private async Task<ChargingSession> FindAsync(Guid userId, int sessionId, CancellationToken ct) =>
        await db.ChargingSessions.Include(s => s.Station).Include(s => s.Connector)
            .SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct)
        ?? throw new NotFoundException("session_not_found", "Şarj oturumu bulunamadı.");

    private SessionDto ToDto(ChargingSession s, DateTimeOffset now) =>
        ToDto(s, s.Station!.Name, s.Connector!.Type, now);

    private SessionDto ToDto(ChargingSession s, string stationName, ConnectorType type, DateTimeOffset now)
    {
        var active = s.Status == ChargingSessionStatus.Active;
        var energy = active
            ? ChargingMath.EnergyKwh(s.PowerKw, now - s.StartedAt, s.MaxEnergyKwh)
            : s.EnergyKwh ?? 0;
        var amount = active ? ChargingMath.Amount(energy, s.PricePerKwh) : s.Amount ?? 0;
        var toFull = ChargingMath.TimeToFull(s.PowerKw, s.MaxEnergyKwh);

        return new SessionDto(
            s.Id, s.StationId, stationName, s.ConnectorId, type, s.AppointmentId, s.VehicleName,
            s.PowerKw, s.PricePerKwh, s.StartedAt, s.EndedAt, s.Status, energy, amount,
            s.DiscountAmount ?? 0, s.CampaignCode, s.PaymentStatus, s.HoldAmount,
            active && toFull < TimeSpan.FromDays(30) ? s.StartedAt + toFull : null);
    }

    private static ConflictException ConnectorBusy() =>
        new("connector_busy", "Bu sokette şu anda başka bir araç şarj oluyor.");
}
