using System.ComponentModel.DataAnnotations;
using EVCharge.Core.Entities;

namespace EVCharge.Core.Bookings;

/// <summary>The "Booking" configuration section: the business rules for appointments and sessions.</summary>
public sealed class BookingOptions
{
    public const string Section = "Booking";

    /// <summary>Charged when booking, separately from the energy.</summary>
    public decimal ReservationFee { get; set; } = 25m;

    /// <summary>Cancelling at least this long before the start refunds the fee.</summary>
    public int FreeCancellationMinutes { get; set; } = 60;

    /// <summary>No session this long after the start: the appointment is a no-show and the socket is freed.</summary>
    public int NoShowGraceMinutes { get; set; } = 15;

    /// <summary>Whether a driver may charge without an appointment. Off: charging needs a booking.</summary>
    public bool AllowWalkIn { get; set; }

    /// <summary>A session may start from an appointment this early.</summary>
    public int EarlyStartMinutes { get; set; } = 10;

    /// <summary>Starts and lengths are multiples of this.</summary>
    public int SlotMinutes { get; set; } = 15;
    public int MinDurationMinutes { get; set; } = 15;
    public int MaxDurationMinutes { get; set; } = 180;
    public int MaxAdvanceDays { get; set; } = 7;
    public int MaxUpcomingPerDriver { get; set; } = 3;

    /// <summary>A walk-in session needs the socket free of other bookings for this long.</summary>
    public int WalkInFreeMinutes { get; set; } = 30;

    /// <summary>Sessions are stopped and billed after this long even if the battery is not full.</summary>
    public int MaxSessionHours { get; set; } = 12;

    /// <summary>A session the driver has not paid this long after it ended is taken from the hold.</summary>
    public int PaymentWindowMinutes { get; set; } = 30;

    /// <summary>Bookings and sessions use the local day of this time zone.</summary>
    public string TimeZone { get; set; } = "Europe/Istanbul";

    /// <summary>Whether the background job expires no-shows and stops full sessions (off in tests).</summary>
    public bool RunHousekeeping { get; set; } = true;
    public int HousekeepingIntervalSeconds { get; set; } = 60;
}

public sealed record CreateAppointmentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Soket seçin.")]
    public int ConnectorId { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Araç seçin.")]
    public int VehicleId { get; init; }

    /// <summary>With an offset, e.g. 2026-12-21T18:00:00+03:00.</summary>
    [Required(ErrorMessage = "Başlangıç saati gerekli.")]
    public DateTimeOffset? StartsAt { get; init; }

    [Range(1, 24 * 60, ErrorMessage = "Süre geçersiz.")]
    public int DurationMinutes { get; init; }

    /// <summary>The card for the reservation fee; the default card when left out.</summary>
    public int? CardId { get; init; }
}

public sealed record AppointmentDto(
    int Id,
    int StationId,
    string StationName,
    string StationAddress,
    int ConnectorId,
    ConnectorType ConnectorType,
    decimal ConnectorPowerKw,
    int? VehicleId,
    string VehicleName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    AppointmentStatus Status,
    decimal ReservationFee,
    // Whether cancelling now would refund the fee.
    bool RefundableIfCancelled,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CancelledAt);

public enum AppointmentScope
{
    /// <summary>Confirmed appointments that have not ended, soonest first.</summary>
    Upcoming,

    /// <summary>Everything else, newest first.</summary>
    Past,
}

public sealed record CancelAppointmentResult(AppointmentDto Appointment, bool Refunded);

/// <summary>When each connector of a station is taken on one local day, for picking a free slot.</summary>
public sealed record StationSchedule(int StationId, DateOnly Date, string TimeZone, IReadOnlyList<ConnectorSchedule> Connectors);

public sealed record ConnectorSchedule(
    int ConnectorId,
    ConnectorType Type,
    decimal PowerKw,
    ConnectorStatus Status,
    IReadOnlyList<BusyInterval> Busy);

public sealed record BusyInterval(DateTimeOffset From, DateTimeOffset To, BusyReason Reason);

public enum BusyReason
{
    Appointment,
    ChargingSession,
}

public interface IAppointmentService
{
    Task<IReadOnlyList<AppointmentDto>> ListAsync(Guid userId, AppointmentScope scope, CancellationToken ct);
    Task<AppointmentDto> GetAsync(Guid userId, int appointmentId, CancellationToken ct);

    /// <summary>Holds the connector and charges the reservation fee; nothing is booked if the payment fails.</summary>
    Task<AppointmentDto> CreateAsync(Guid userId, CreateAppointmentRequest request, CancellationToken ct);

    /// <summary>Refunds the fee when cancelled early enough.</summary>
    Task<CancelAppointmentResult> CancelAsync(Guid userId, int appointmentId, CancellationToken ct);

    Task<StationSchedule> GetScheduleAsync(int stationId, DateOnly? date, CancellationToken ct);
}

public sealed record StartSessionRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Soket seçin.")]
    public int ConnectorId { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Araç seçin.")]
    public int VehicleId { get; init; }

    /// <summary>The card the energy is charged to; the default card when left out.</summary>
    public int? CardId { get; init; }
}

public sealed record PaySessionRequest
{
    /// <summary>The card to pay with; the default card when left out.</summary>
    public int? CardId { get; init; }
}

public sealed record SessionDto(
    int Id,
    int StationId,
    string StationName,
    int ConnectorId,
    ConnectorType ConnectorType,
    int? AppointmentId,
    string VehicleName,
    decimal PowerKw,
    decimal PricePerKwh,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    ChargingSessionStatus Status,
    // Delivered so far (active) or in total (completed).
    decimal EnergyKwh,
    // What it costs so far (active) or what was charged (completed, after any discount).
    decimal Amount,
    decimal DiscountAmount,
    string? CampaignCode,
    SessionPaymentStatus PaymentStatus,
    // Held on the card when the session started: the most it can cost. Only the real amount is taken.
    decimal HoldAmount,
    // When the battery will be full at this rate, while active.
    DateTimeOffset? EstimatedFullAt);

public interface IChargingSessionService
{
    /// <summary>Starts charging: from the driver's appointment on that connector, or as a walk-in if it is free.</summary>
    Task<SessionDto> StartAsync(Guid userId, StartSessionRequest request, CancellationToken ct);

    /// <summary>Stops charging; the session then waits for the driver to pay (see <see cref="PayAsync"/>).</summary>
    Task<SessionDto> StopAsync(Guid userId, int sessionId, CancellationToken ct);

    /// <summary>
    /// Pays a completed session that is awaiting payment or whose payment failed: from the hold
    /// when it is the card the charge started with, otherwise by charging the chosen card.
    /// </summary>
    Task<SessionDto> PayAsync(Guid userId, int sessionId, int? cardId, CancellationToken ct);
    Task<SessionDto> GetAsync(Guid userId, int sessionId, CancellationToken ct);
    Task<SessionDto?> GetActiveAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<SessionDto>> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct);
}

/// <summary>
/// The time-driven rules: no-shows, sessions that filled the battery or ran too long, and
/// completed sessions whose payment was interrupted.
/// </summary>
public interface IBookingHousekeeping
{
    Task<HousekeepingResult> RunAsync(CancellationToken ct);
}

public sealed record HousekeepingResult(int NoShows, int SessionsStopped, int PaymentsSettled = 0);

/// <summary>The arithmetic of a simulated charge, kept pure so it is easy to check.</summary>
public static class ChargingMath
{
    public static decimal EnergyKwh(decimal powerKw, TimeSpan elapsed, decimal maxEnergyKwh)
    {
        var hours = (decimal)Math.Max(0, elapsed.TotalHours);
        return Math.Round(Math.Min(powerKw * hours, maxEnergyKwh), 3, MidpointRounding.AwayFromZero);
    }

    public static decimal Amount(decimal energyKwh, decimal pricePerKwh) =>
        Math.Round(energyKwh * pricePerKwh, 2, MidpointRounding.AwayFromZero);

    /// <summary>How long the battery takes to fill at <paramref name="powerKw"/>.</summary>
    public static TimeSpan TimeToFull(decimal powerKw, decimal maxEnergyKwh) =>
        powerKw <= 0 ? TimeSpan.MaxValue : TimeSpan.FromHours((double)(maxEnergyKwh / powerKw));
}
