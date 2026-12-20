namespace EVCharge.Core.Entities;

/// <summary>
/// A business that owns and runs charging stations on the platform. Its managers may only
/// see and change data that belongs to it.
/// </summary>
public class Operator
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TaxNumber { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string? ContactPhone { get; set; }
    public OperatorStatus Status { get; set; } = OperatorStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; }

    public List<AppUser> Managers { get; set; } = [];
}

public enum OperatorStatus
{
    /// <summary>Applied; waiting for an admin to approve.</summary>
    Pending,
    Approved,
    Suspended,
}
