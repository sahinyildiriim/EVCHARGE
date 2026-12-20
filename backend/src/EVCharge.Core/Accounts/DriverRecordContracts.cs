using System.ComponentModel.DataAnnotations;
using EVCharge.Core.Entities;

namespace EVCharge.Core.Accounts;

// ---- RFID cards ---------------------------------------------------------------------------

public static class RfidRules
{
    public const int MaxPerDriver = 5;
}

public sealed record SaveRfidCardRequest
{
    [Required(ErrorMessage = "Kart adı gerekli.")]
    [StringLength(40, ErrorMessage = "Kart adı en fazla 40 karakter olabilir.")]
    public string Name { get; init; } = string.Empty;

    /// <summary>The UID printed on the card: 4, 7 or 10 bytes in hex, spaces or colons allowed.</summary>
    [Required(ErrorMessage = "Kart numarası gerekli.")]
    [StringLength(40, ErrorMessage = "Geçerli bir kart numarası girin.")]
    public string Uid { get; init; } = string.Empty;
}

public sealed record UpdateRfidCardRequest
{
    [StringLength(40, MinimumLength = 1, ErrorMessage = "Kart adı 1–40 karakter olmalı.")]
    public string? Name { get; init; }

    public bool? IsActive { get; init; }
}

/// <summary><see cref="Uid"/> is formatted for display, e.g. "04 A2 1B 9C".</summary>
public sealed record RfidCardDto(int Id, string Name, string Uid, bool IsActive, DateTimeOffset CreatedAt);

public interface IRfidCardService
{
    Task<IReadOnlyList<RfidCardDto>> ListAsync(Guid userId, CancellationToken ct);
    Task<RfidCardDto> AddAsync(Guid userId, SaveRfidCardRequest request, CancellationToken ct);
    Task<RfidCardDto> UpdateAsync(Guid userId, int cardId, UpdateRfidCardRequest request, CancellationToken ct);
    Task DeleteAsync(Guid userId, int cardId, CancellationToken ct);
}

// ---- Support requests ---------------------------------------------------------------------

public static class SupportRules
{
    /// <summary>A day's worth; more is likely a stuck button or abuse.</summary>
    public const int MaxPerDay = 5;
}

public sealed record CreateSupportRequest
{
    [Required(ErrorMessage = "Konu seçin.")]
    public SupportTopic? Topic { get; init; }

    [Required(ErrorMessage = "Mesaj gerekli.")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "Mesaj 10–2000 karakter olmalı.")]
    public string Message { get; init; } = string.Empty;

    public int? SessionId { get; init; }
    public int? AppointmentId { get; init; }
}

/// <summary><see cref="Reference"/> is what the driver quotes, e.g. "DT-000042".</summary>
public sealed record SupportRequestDto(
    int Id,
    string Reference,
    SupportTopic Topic,
    string Message,
    int? SessionId,
    int? AppointmentId,
    SupportRequestStatus Status,
    DateTimeOffset CreatedAt);

public interface ISupportRequestService
{
    Task<IReadOnlyList<SupportRequestDto>> ListAsync(Guid userId, CancellationToken ct);

    /// <summary>Saves the request and e-mails the driver a confirmation.</summary>
    Task<SupportRequestDto> CreateAsync(Guid userId, CreateSupportRequest request, CancellationToken ct);
}

// ---- Billing ------------------------------------------------------------------------------

public sealed record SaveBillingProfileRequest
{
    [Required(ErrorMessage = "Fatura tipini seçin.")]
    public BillingType? Type { get; init; }

    /// <summary>Full name for individuals, company title for companies.</summary>
    [Required(ErrorMessage = "Ad soyad ya da şirket unvanı gerekli.")]
    [StringLength(150, ErrorMessage = "Ad ya da unvan en fazla 150 karakter olabilir.")]
    public string Name { get; init; } = string.Empty;

    /// <summary>TC kimlik no (11 digits) or vergi no (10 digits).</summary>
    [Required(ErrorMessage = "Kimlik ya da vergi numarası gerekli.")]
    public string TaxId { get; init; } = string.Empty;

    [StringLength(100, ErrorMessage = "Vergi dairesi en fazla 100 karakter olabilir.")]
    public string? TaxOffice { get; init; }

    [Required(ErrorMessage = "Fatura adresi gerekli.")]
    [StringLength(300, MinimumLength = 10, ErrorMessage = "Fatura adresi 10–300 karakter olmalı.")]
    public string Address { get; init; } = string.Empty;
}

public sealed record BillingProfileDto(
    BillingType Type, string Name, string TaxId, string? TaxOffice, string Address, DateTimeOffset UpdatedAt);

public interface IBillingProfileService
{
    Task<BillingProfileDto?> GetAsync(Guid userId, CancellationToken ct);
    Task<BillingProfileDto> SaveAsync(Guid userId, SaveBillingProfileRequest request, CancellationToken ct);
}

// ---- Statistics ---------------------------------------------------------------------------

/// <summary>One local month (Europe/Istanbul) of completed charges; months without charges are zeros.</summary>
public sealed record MonthlyStatistics(
    int Year, int Month, decimal EnergyKwh, decimal Amount, int SessionCount, decimal? AveragePricePerKwh);

public sealed record ChargingStatistics(
    IReadOnlyList<MonthlyStatistics> Months,
    decimal TotalEnergyKwh,
    decimal TotalAmount,
    int TotalSessions,
    decimal? AveragePricePerKwh,
    decimal TotalDiscount);

public interface IStatisticsService
{
    /// <summary>The last <paramref name="months"/> months including this one, oldest first.</summary>
    Task<ChargingStatistics> GetAsync(Guid userId, int months, CancellationToken ct);
}
