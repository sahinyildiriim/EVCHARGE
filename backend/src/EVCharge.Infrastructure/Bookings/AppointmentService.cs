using EVCharge.Core.Bookings;
using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Infrastructure.Data;
using EVCharge.Infrastructure.Data.Configurations;
using EVCharge.Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace EVCharge.Infrastructure.Bookings;

public sealed class AppointmentService(
    AppDbContext db,
    PaymentRecorder payments,
    IOptions<BookingOptions> options,
    TimeProvider clock,
    ILogger<AppointmentService> logger) : IAppointmentService
{
    private BookingOptions Rules => options.Value;

    public async Task<IReadOnlyList<AppointmentDto>> ListAsync(Guid userId, AppointmentScope scope, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var mine = db.Appointments.AsNoTracking().Where(a => a.UserId == userId);
        var upcoming = mine.Where(a => a.Status == AppointmentStatus.Confirmed && a.EndsAt > now);

        var list = scope == AppointmentScope.Upcoming
            ? await Project(upcoming.OrderBy(a => a.StartsAt)).ToListAsync(ct)
            : await Project(mine.Where(a => !(a.Status == AppointmentStatus.Confirmed && a.EndsAt > now))
                .OrderByDescending(a => a.StartsAt).Take(100)).ToListAsync(ct);
        return list.Select(r => ToDto(r, now)).ToList();
    }

    public async Task<AppointmentDto> GetAsync(Guid userId, int appointmentId, CancellationToken ct)
    {
        var row = await Project(db.Appointments.AsNoTracking().Where(a => a.Id == appointmentId && a.UserId == userId))
            .SingleOrDefaultAsync(ct) ?? throw AppointmentNotFound();
        return ToDto(row, clock.GetUtcNow());
    }

    public async Task<AppointmentDto> CreateAsync(Guid userId, CreateAppointmentRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var (startsAt, endsAt) = ValidateWindow(request, now);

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

        var upcoming = await db.Appointments.CountAsync(a =>
            a.UserId == userId && a.Status == AppointmentStatus.Confirmed && a.EndsAt > now, ct);
        if (upcoming >= Rules.MaxUpcomingPerDriver)
        {
            throw new ConflictException("too_many_appointments",
                $"Aynı anda en fazla {Rules.MaxUpcomingPerDriver} yaklaşan randevunuz olabilir.");
        }

        if (await db.Appointments.AnyAsync(a => a.UserId == userId && a.Status == AppointmentStatus.Confirmed
                && a.StartsAt < endsAt && a.EndsAt > startsAt, ct))
        {
            throw new ConflictException("overlapping_appointment", "Bu saatlerde başka bir randevunuz var.");
        }

        if (await db.Appointments.AnyAsync(a => a.ConnectorId == connector.Id && a.Status == AppointmentStatus.Confirmed
                && a.StartsAt < endsAt && a.EndsAt > startsAt, ct)
            || await ChargingRunsIntoAsync(connector.Id, startsAt, ct))
        {
            throw SlotTaken();
        }

        var appointment = new Appointment
        {
            UserId = userId,
            StationId = connector.StationId,
            ConnectorId = connector.Id,
            VehicleId = vehicle.Id,
            VehicleName = vehicle.Name,
            StartsAt = startsAt,
            EndsAt = endsAt,
            ReservationFee = Rules.ReservationFee,
            CreatedAt = now,
        };
        db.Appointments.Add(appointment);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: AppointmentConfiguration.OverlapConstraint,
        })
        {
            // Another driver booked the same slot a moment earlier.
            throw SlotTaken();
        }

        if (appointment.ReservationFee <= 0)
        {
            await transaction.CommitAsync(ct);
        }
        else
        {
            var payment = await payments.ChargeAsync(
                userId, card, PaymentKind.ReservationFee, appointment.ReservationFee,
                $"Rezervasyon ücreti · {connector.Station!.Name}",
                orderId: $"appointment-{appointment.Id}-fee",
                appointmentId: appointment.Id, sessionId: null, ct);
            if (payment.Status != PaymentStatus.Succeeded)
            {
                // Rolling back releases the slot: nothing is booked without the fee.
                throw new PaymentFailedException("payment_declined",
                    $"Rezervasyon ücreti alınamadı. {payment.FailureReason}".Trim());
            }

            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch
            {
                // The fee was taken but the booking did not stick: give the money back.
                if (!await payments.RefundAsync(payment, CancellationToken.None))
                {
                    logger.LogCritical("Fee {Reference} was taken for an appointment that was not saved and could not be refunded",
                        payment.ProviderReference);
                }

                throw;
            }
        }

        logger.LogInformation("Appointment {AppointmentId} booked on connector {ConnectorId}", appointment.Id, connector.Id);
        return await GetAsync(userId, appointment.Id, ct);
    }

    public async Task<CancelAppointmentResult> CancelAsync(Guid userId, int appointmentId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.BeginLockedAsync("bookings", userId, ct);

        var appointment = await db.Appointments
            .SingleOrDefaultAsync(a => a.Id == appointmentId && a.UserId == userId, ct)
            ?? throw AppointmentNotFound();
        if (appointment.Status != AppointmentStatus.Confirmed || appointment.EndsAt <= now)
        {
            throw new ConflictException("appointment_not_cancellable", "Bu randevu artık iptal edilemez.");
        }

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledAt = now;

        var refunded = false;
        if (IsRefundable(appointment, now))
        {
            var fee = await db.Payments.SingleOrDefaultAsync(p => p.AppointmentId == appointment.Id
                && p.Kind == PaymentKind.ReservationFee && p.Status == PaymentStatus.Succeeded, ct);
            if (fee is not null)
            {
                refunded = await payments.RefundAsync(fee, ct);
                if (!refunded)
                {
                    throw new PaymentFailedException("refund_failed", "Ücret iadesi yapılamadı. Lütfen tekrar deneyin.");
                }
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new CancelAppointmentResult(await GetAsync(userId, appointment.Id, ct), refunded);
    }

    public async Task<StationSchedule> GetScheduleAsync(int stationId, DateOnly? date, CancellationToken ct)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Rules.TimeZone);
        var now = clock.GetUtcNow();
        var day = date ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var from = LocalMidnight(day, zone);
        var to = LocalMidnight(day.AddDays(1), zone);

        var connectors = await db.Connectors.AsNoTracking()
            .Where(c => c.StationId == stationId && c.Station!.IsActive)
            .OrderBy(c => c.PowerKw).ThenBy(c => c.Id)
            .ToListAsync(ct);
        if (connectors.Count == 0)
        {
            throw new NotFoundException("station_not_found", "İstasyon bulunamadı.");
        }

        var ids = connectors.Select(c => c.Id).ToList();
        var appointments = await db.Appointments.AsNoTracking()
            .Where(a => ids.Contains(a.ConnectorId) && a.Status == AppointmentStatus.Confirmed
                && a.StartsAt < to && a.EndsAt > from)
            .Select(a => new { a.ConnectorId, a.StartsAt, a.EndsAt })
            .ToListAsync(ct);
        var sessions = await db.ChargingSessions.AsNoTracking()
            .Where(s => ids.Contains(s.ConnectorId) && s.Status == ChargingSessionStatus.Active)
            .Select(s => new { s.ConnectorId, s.StartedAt, s.PowerKw, s.MaxEnergyKwh })
            .ToListAsync(ct);

        var schedule = connectors.Select(c => new ConnectorSchedule(
            c.Id, c.Type, c.PowerKw, c.Status,
            appointments.Where(a => a.ConnectorId == c.Id)
                .Select(a => new BusyInterval(a.StartsAt, a.EndsAt, BusyReason.Appointment))
                .Concat(sessions.Where(s => s.ConnectorId == c.Id).Select(s => new BusyInterval(
                    s.StartedAt, ExpectedEnd(s.StartedAt, s.PowerKw, s.MaxEnergyKwh), BusyReason.ChargingSession)))
                .Where(b => b.To > from && b.From < to)
                .OrderBy(b => b.From)
                .ToList()))
            .ToList();

        return new StationSchedule(stationId, day, Rules.TimeZone, schedule);
    }

    private (DateTimeOffset Starts, DateTimeOffset Ends) ValidateWindow(CreateAppointmentRequest request, DateTimeOffset now)
    {
        var startsAt = request.StartsAt!.Value.ToUniversalTime();
        var slot = Rules.SlotMinutes;

        if (startsAt.Second != 0 || startsAt.Millisecond != 0 || startsAt.Minute % slot != 0)
        {
            throw ValidationFailedException.ForField("start_not_on_slot", "startsAt",
                $"Randevular {slot} dakikalık dilimlerle başlar (ör. 18:00, 18:{slot:00}).");
        }

        if (startsAt <= now)
        {
            throw ValidationFailedException.ForField("start_in_past", "startsAt", "Geçmiş bir saate randevu alınamaz.");
        }

        if (startsAt > now.AddDays(Rules.MaxAdvanceDays))
        {
            throw ValidationFailedException.ForField("start_too_far", "startsAt",
                $"En fazla {Rules.MaxAdvanceDays} gün sonrasına randevu alabilirsiniz.");
        }

        var duration = request.DurationMinutes;
        if (duration < Rules.MinDurationMinutes || duration > Rules.MaxDurationMinutes || duration % slot != 0)
        {
            throw ValidationFailedException.ForField("invalid_duration", "durationMinutes",
                $"Süre {Rules.MinDurationMinutes} ile {Rules.MaxDurationMinutes} dakika arasında ve {slot} dakikanın katı olmalı.");
        }

        return (startsAt, startsAt.AddMinutes(duration));
    }

    /// <summary>Whether a charge going on now on the connector would still be running at <paramref name="startsAt"/>.</summary>
    private async Task<bool> ChargingRunsIntoAsync(int connectorId, DateTimeOffset startsAt, CancellationToken ct)
    {
        var active = await db.ChargingSessions.AsNoTracking()
            .Where(s => s.ConnectorId == connectorId && s.Status == ChargingSessionStatus.Active)
            .Select(s => new { s.StartedAt, s.PowerKw, s.MaxEnergyKwh })
            .SingleOrDefaultAsync(ct);
        return active is not null && ExpectedEnd(active.StartedAt, active.PowerKw, active.MaxEnergyKwh) > startsAt;
    }

    private DateTimeOffset ExpectedEnd(DateTimeOffset startedAt, decimal powerKw, decimal maxEnergyKwh)
    {
        var toFull = ChargingMath.TimeToFull(powerKw, maxEnergyKwh);
        var cap = TimeSpan.FromHours(Rules.MaxSessionHours);
        return startedAt + (toFull < cap ? toFull : cap);
    }

    private bool IsRefundable(Appointment appointment, DateTimeOffset now) =>
        now <= appointment.StartsAt.AddMinutes(-Rules.FreeCancellationMinutes);

    private static DateTimeOffset LocalMidnight(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    private static IQueryable<AppointmentRow> Project(IQueryable<Appointment> query) =>
        query.Select(a => new AppointmentRow(
            a.Id, a.StationId, a.Station!.Name, a.Station.Address, a.ConnectorId, a.Connector!.Type, a.Connector.PowerKw,
            a.VehicleId, a.VehicleName, a.StartsAt, a.EndsAt, a.Status, a.ReservationFee, a.CreatedAt, a.CancelledAt));

    private AppointmentDto ToDto(AppointmentRow r, DateTimeOffset now) => new(
        r.Id, r.StationId, r.StationName, r.StationAddress, r.ConnectorId, r.ConnectorType, r.ConnectorPowerKw,
        r.VehicleId, r.VehicleName, r.StartsAt, r.EndsAt, r.Status, r.ReservationFee,
        RefundableIfCancelled: r.Status == AppointmentStatus.Confirmed && now <= r.StartsAt.AddMinutes(-Rules.FreeCancellationMinutes),
        r.CreatedAt, r.CancelledAt);

    private sealed record AppointmentRow(
        int Id, int StationId, string StationName, string StationAddress, int ConnectorId, ConnectorType ConnectorType,
        decimal ConnectorPowerKw, int? VehicleId, string VehicleName, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
        AppointmentStatus Status, decimal ReservationFee, DateTimeOffset CreatedAt, DateTimeOffset? CancelledAt);

    private static NotFoundException AppointmentNotFound() => new("appointment_not_found", "Randevu bulunamadı.");

    private static ConflictException SlotTaken() => new("slot_taken", "Bu soket seçtiğiniz saatte dolu. Başka bir saat seçin.");
}
