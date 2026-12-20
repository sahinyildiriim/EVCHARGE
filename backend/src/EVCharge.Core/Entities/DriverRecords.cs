namespace EVCharge.Core.Entities;

/// <summary>
/// An RFID card linked to the account. There is no charger hardware yet, so it is only kept;
/// the UID is unique across all accounts so a card cannot belong to two drivers.
/// </summary>
public class RfidCard
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Upper-case hex without separators, e.g. 04A21B9C.</summary>
    public string Uid { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

public class SupportRequest
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public SupportTopic Topic { get; set; }
    public string Message { get; set; } = string.Empty;

    /// <summary>The charge or appointment it is about, if the driver picked one.</summary>
    public int? SessionId { get; set; }
    public int? AppointmentId { get; set; }

    public SupportRequestStatus Status { get; set; } = SupportRequestStatus.Open;
    public DateTimeOffset CreatedAt { get; set; }
}

public enum SupportTopic
{
    Charging,
    Payment,
    Appointment,
    Account,
    Other,
}

public enum SupportRequestStatus
{
    Open,
    Resolved,
}

/// <summary>Who the invoices are made out to. One per driver.</summary>
public class BillingProfile
{
    public Guid UserId { get; set; }
    public BillingType Type { get; set; }

    /// <summary>The person's full name, or the company's title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>TC kimlik no (11 digits) for individuals, vergi no (10 digits) for companies.</summary>
    public string TaxId { get; set; } = string.Empty;

    /// <summary>Companies only.</summary>
    public string? TaxOffice { get; set; }

    public string Address { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }
}

public enum BillingType
{
    Individual,
    Corporate,
}
