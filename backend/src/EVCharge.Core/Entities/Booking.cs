namespace EVCharge.Core.Entities;

/// <summary>A connector held for a driver for a time window, paid for with a reservation fee.</summary>
public class Appointment
{
    public int Id { get; set; }
    public Guid UserId { get; set; }

    public int StationId { get; set; }
    public Station? Station { get; set; }
    public int ConnectorId { get; set; }
    public Connector? Connector { get; set; }

    /// <summary>Null once the vehicle is deleted; <see cref="VehicleName"/> keeps what was booked.</summary>
    public int? VehicleId { get; set; }
    public string VehicleName { get; set; } = string.Empty;

    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Confirmed;
    public decimal ReservationFee { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
}

public enum AppointmentStatus
{
    /// <summary>Paid and holding the connector. The only status that blocks the slot.</summary>
    Confirmed,

    /// <summary>A charging session was started from it.</summary>
    Fulfilled,

    Cancelled,

    /// <summary>No session started within the grace period; the connector was released.</summary>
    NoShow,
}

/// <summary>
/// A (simulated) charge: the energy delivered is the elapsed time at the session's power, capped
/// at the vehicle's battery. Paid when it ends.
/// </summary>
public class ChargingSession
{
    public int Id { get; set; }
    public Guid UserId { get; set; }

    public int StationId { get; set; }
    public Station? Station { get; set; }
    public int ConnectorId { get; set; }
    public Connector? Connector { get; set; }
    public int? AppointmentId { get; set; }

    public int? VehicleId { get; set; }
    public string VehicleName { get; set; } = string.Empty;

    /// <summary>What the car and the socket agree on: the lower of the two.</summary>
    public decimal PowerKw { get; set; }

    /// <summary>The most energy the session can deliver: the battery capacity.</summary>
    public decimal MaxEnergyKwh { get; set; }

    /// <summary>The connector's price when the session started; later price changes do not apply.</summary>
    public decimal PricePerKwh { get; set; }

    /// <summary>The card the session is paid with; null if it was deleted since.</summary>
    public int? CardId { get; set; }

    /// <summary>
    /// The pre-authorisation taken when the session started: the most it can cost (the full
    /// battery at the session's price). Captured down to the real amount when it ends.
    /// </summary>
    public string? HoldReference { get; set; }
    public decimal HoldAmount { get; set; }
    public HoldStatus HoldStatus { get; set; } = HoldStatus.None;

    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public ChargingSessionStatus Status { get; set; } = ChargingSessionStatus.Active;

    public decimal? EnergyKwh { get; set; }

    /// <summary>The energy at the session's price, before any discount.</summary>
    public decimal? GrossAmount { get; set; }

    /// <summary>Taken off by a campaign; zero when none applied.</summary>
    public decimal? DiscountAmount { get; set; }
    public string? CampaignCode { get; set; }

    /// <summary>What the driver pays: gross minus discount.</summary>
    public decimal? Amount { get; set; }
    public SessionPaymentStatus PaymentStatus { get; set; } = SessionPaymentStatus.Pending;
}

public enum ChargingSessionStatus
{
    Active,
    Completed,
}

public enum HoldStatus
{
    None,
    Held,
    Captured,
    Released,

    /// <summary>The capture failed; the hold may still sit on the card until the bank drops it.</summary>
    CaptureFailed,
}

public enum SessionPaymentStatus
{
    /// <summary>Still charging, or ended and not paid yet.</summary>
    Pending,
    Paid,

    /// <summary>The card was declined; the driver can retry with another card.</summary>
    Failed,

    /// <summary>
    /// Ended and waiting for the driver to pay with a card of their choice. Left unpaid for
    /// Booking:PaymentWindowMinutes, it is taken from the hold made at the start.
    /// </summary>
    AwaitingPayment,
}

/// <summary>A saved card. Only what the provider gives back is kept: never the number or the CVC.</summary>
public class PaymentCard
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public string Holder { get; set; } = string.Empty;
    public CardBrand Brand { get; set; }
    public string Last4 { get; set; } = string.Empty;
    public int ExpiryMonth { get; set; }
    public int ExpiryYear { get; set; }

    /// <summary>The payment provider's reference for charging this card.</summary>
    public string ProviderToken { get; set; } = string.Empty;

    /// <summary>The provider's key for the driver as a card holder (iyzico's cardUserKey).</summary>
    public string? ProviderCustomerKey { get; set; }

    public bool IsDefault { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public enum CardBrand
{
    Visa,
    Mastercard,
    Troy,
    Amex,
}

/// <summary>Money that moved, or was meant to: kept even when the card or the account is gone.</summary>
public class Payment
{
    public long Id { get; set; }

    /// <summary>Null after the account was deleted; the record stays for accounting.</summary>
    public Guid? UserId { get; set; }

    public PaymentKind Kind { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "TRY";
    public PaymentStatus Status { get; set; }

    public int? AppointmentId { get; set; }
    public int? SessionId { get; set; }

    /// <summary>A line the driver recognises, e.g. the station's name.</summary>
    public string Description { get; set; } = string.Empty;

    public int? CardId { get; set; }
    public CardBrand? CardBrand { get; set; }
    public string? CardLast4 { get; set; }

    /// <summary>The campaign discount already taken off <see cref="Amount"/>.</summary>
    public decimal DiscountAmount { get; set; }
    public string? CampaignCode { get; set; }

    public string Provider { get; set; } = string.Empty;
    public string? ProviderReference { get; set; }
    public string? FailureReason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RefundedAt { get; set; }
}

public enum PaymentKind
{
    ReservationFee,
    Charging,
}

public enum PaymentStatus
{
    Succeeded,
    Failed,
    Refunded,
}
