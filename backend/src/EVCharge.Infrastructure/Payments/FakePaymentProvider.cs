using System.Collections.Concurrent;
using EVCharge.Core.Payments;

namespace EVCharge.Infrastructure.Payments;

/// <summary>
/// Stands in for iyzico in tests and when no iyzico keys are set. No money moves. It mimics the
/// iyzico sandbox's test cards: <see cref="DeclinedCardNumber"/> is saved but every charge or hold
/// on it is declined; holds on <see cref="NoCaptureCardNumber"/> succeed but cannot be captured.
/// </summary>
public sealed class FakePaymentProvider : IPaymentProvider
{
    /// <summary>iyzico sandbox "not sufficient funds".</summary>
    public const string DeclinedCardNumber = "4111111111111129";

    /// <summary>iyzico sandbox "success but cannot be cancelled, refunded or post-authorised".</summary>
    public const string NoCaptureCardNumber = "5406670000000009";

    private const string DeclinePrefix = "fake_decline_";
    private const string NoCapturePrefix = "fake_nocapture_";

    private readonly ConcurrentDictionary<string, decimal> _holds = new();

    public string Name => "fake";

    public Task<CardTokenization> SaveCardAsync(CardDetails card, CardOwner owner, CancellationToken ct)
    {
        var prefix = card.Number switch
        {
            DeclinedCardNumber => DeclinePrefix,
            NoCaptureCardNumber => NoCapturePrefix,
            _ => "fake_card_",
        };
        return Task.FromResult(new CardTokenization(
            true, prefix + Guid.NewGuid().ToString("N"), owner.CustomerKey ?? "fake_user_" + owner.UserId.ToString("N"), null));
    }

    public Task DeleteCardAsync(StoredCard card, CancellationToken ct) => Task.CompletedTask;

    public Task<ChargeResult> ChargeAsync(StoredCard card, PaymentOrder order, CancellationToken ct) =>
        Task.FromResult(Declined(card) ?? new ChargeResult(true, "fake_pay_" + Guid.NewGuid().ToString("N"), null));

    public Task<ChargeResult> AuthorizeAsync(StoredCard card, PaymentOrder order, CancellationToken ct)
    {
        if (Declined(card) is { } declined)
        {
            return Task.FromResult(declined);
        }

        var prefix = card.Token.StartsWith(NoCapturePrefix, StringComparison.Ordinal) ? "fake_nocapture_hold_" : "fake_hold_";
        var reference = prefix + Guid.NewGuid().ToString("N");
        _holds[reference] = order.Amount;
        return Task.FromResult(new ChargeResult(true, reference, null));
    }

    public Task<ChargeResult> CaptureAsync(string authorizationReference, decimal amount, CancellationToken ct)
    {
        if (authorizationReference.StartsWith("fake_nocapture_hold_", StringComparison.Ordinal))
        {
            return Task.FromResult(new ChargeResult(false, null, "Bu işlem için provizyon kapama yapılamıyor."));
        }

        if (!_holds.TryRemove(authorizationReference, out var held) || amount > held)
        {
            return Task.FromResult(new ChargeResult(false, null, "Provizyon bulunamadı ya da tutar provizyonu aşıyor."));
        }

        return Task.FromResult(new ChargeResult(true, authorizationReference, null));
    }

    public Task<ChargeResult> ReleaseAsync(string authorizationReference, CancellationToken ct)
    {
        _holds.TryRemove(authorizationReference, out _);
        return Task.FromResult(new ChargeResult(true, authorizationReference, null));
    }

    public Task<ChargeResult> RefundAsync(string paymentReference, decimal amount, CancellationToken ct) =>
        Task.FromResult(new ChargeResult(true, "fake_refund_" + Guid.NewGuid().ToString("N"), null));

    private static ChargeResult? Declined(StoredCard card) =>
        card.Token.StartsWith(DeclinePrefix, StringComparison.Ordinal)
            ? new ChargeResult(false, null, "Kartınızın bakiyesi yetersiz.")
            : null;
}
