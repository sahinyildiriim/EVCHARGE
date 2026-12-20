using System.ComponentModel.DataAnnotations;
using EVCharge.Core.Entities;

namespace EVCharge.Core.Payments;

/// <summary>
/// The payment service provider: iyzico, or a fake one in tests and when no keys are set.
/// The card number and CVC pass through <see cref="SaveCardAsync"/> once and are never stored.
/// </summary>
public interface IPaymentProvider
{
    string Name { get; }

    /// <summary>
    /// Stores the card with the provider. <see cref="CardOwner.CustomerKey"/> is the provider's key for
    /// the driver's earlier cards, if any, so all of a driver's cards sit under one customer.
    /// </summary>
    Task<CardTokenization> SaveCardAsync(CardDetails card, CardOwner owner, CancellationToken ct);

    Task DeleteCardAsync(StoredCard card, CancellationToken ct);

    /// <summary>Takes the amount from a stored card now.</summary>
    Task<ChargeResult> ChargeAsync(StoredCard card, PaymentOrder order, CancellationToken ct);

    /// <summary>Holds the amount on a stored card (pre-authorisation) without taking it.</summary>
    Task<ChargeResult> AuthorizeAsync(StoredCard card, PaymentOrder order, CancellationToken ct);

    /// <summary>Takes up to the held amount; the rest of the hold is released.</summary>
    Task<ChargeResult> CaptureAsync(string authorizationReference, decimal amount, CancellationToken ct);

    /// <summary>Drops a hold that will not be captured.</summary>
    Task<ChargeResult> ReleaseAsync(string authorizationReference, CancellationToken ct);

    /// <summary>Gives back a payment taken by <see cref="ChargeAsync"/> or <see cref="CaptureAsync"/>.</summary>
    Task<ChargeResult> RefundAsync(string paymentReference, decimal amount, CancellationToken ct);
}

public sealed record CardDetails(string Holder, string Number, int ExpiryMonth, int ExpiryYear, string Cvc);

public sealed record CardOwner(Guid UserId, string Email, string? CustomerKey);

public sealed record StoredCard(string? CustomerKey, string Token);

/// <summary>
/// One payment. <see cref="OrderId"/> is unique per attempt (e.g. "session-12-capture-1");
/// the payer's name and e-mail go to the provider, which requires a buyer.
/// </summary>
public sealed record PaymentOrder(
    string OrderId, decimal Amount, string Description, string Category, Guid PayerId, string PayerName, string PayerEmail);

public sealed record CardTokenization(bool Succeeded, string? Token, string? CustomerKey, string? FailureReason);

public sealed record ChargeResult(bool Succeeded, string? Reference, string? FailureReason);

public static class PaymentRules
{
    public const int MaxCardsPerDriver = 5;
}

public sealed record AddCardRequest
{
    [Required(ErrorMessage = "Kart üzerindeki isim gerekli.")]
    [StringLength(60, ErrorMessage = "Kart üzerindeki isim en fazla 60 karakter olabilir.")]
    public string Holder { get; init; } = string.Empty;

    /// <summary>Digits, optionally with spaces. Checked, sent to the provider, then forgotten.</summary>
    [Required(ErrorMessage = "Kart numarası gerekli.")]
    [StringLength(23, ErrorMessage = "Geçerli bir kart numarası girin.")]
    public string Number { get; init; } = string.Empty;

    [Range(1, 12, ErrorMessage = "Son kullanma ayı 1 ile 12 arasında olmalı.")]
    public int ExpiryMonth { get; init; }

    /// <summary>Four digits, e.g. 2029.</summary>
    [Range(2000, 2100, ErrorMessage = "Son kullanma yılını dört haneli girin.")]
    public int ExpiryYear { get; init; }

    [Required(ErrorMessage = "Güvenlik kodu gerekli.")]
    [RegularExpression(@"^\d{3,4}$", ErrorMessage = "Güvenlik kodu 3 ya da 4 haneli olmalı.")]
    public string Cvc { get; init; } = string.Empty;
}

public sealed record PaymentCardDto(
    int Id,
    string Holder,
    CardBrand Brand,
    string Last4,
    int ExpiryMonth,
    int ExpiryYear,
    bool IsDefault);

public interface IPaymentCardService
{
    Task<IReadOnlyList<PaymentCardDto>> ListAsync(Guid userId, CancellationToken ct);

    /// <summary>The first card becomes the default.</summary>
    Task<PaymentCardDto> AddAsync(Guid userId, AddCardRequest request, CancellationToken ct);
    Task DeleteAsync(Guid userId, int cardId, CancellationToken ct);
    Task<PaymentCardDto> SetDefaultAsync(Guid userId, int cardId, CancellationToken ct);
}

public sealed record PaymentDto(
    long Id,
    PaymentKind Kind,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string Description,
    CardBrand? CardBrand,
    string? CardLast4,
    decimal DiscountAmount,
    string? CampaignCode,
    int? AppointmentId,
    int? SessionId,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RefundedAt);

public interface IPaymentHistoryService
{
    /// <summary>The driver's payments, newest first.</summary>
    Task<IReadOnlyList<PaymentDto>> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct);
}
