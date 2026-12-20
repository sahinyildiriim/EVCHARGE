using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Infrastructure.Payments;

/// <summary>Talks to the payment provider and writes down every payment attempt.</summary>
public sealed class PaymentRecorder(AppDbContext db, IPaymentProvider provider, TimeProvider clock)
{
    /// <summary>
    /// The card to pay with: the given one, which must be the driver's, or else the default.
    /// </summary>
    public async Task<PaymentCard> ResolveCardAsync(Guid userId, int? cardId, CancellationToken ct)
    {
        if (cardId is { } id)
        {
            return await db.PaymentCards.SingleOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
                ?? throw new NotFoundException("card_not_found", "Kart bulunamadı.");
        }

        return await db.PaymentCards.SingleOrDefaultAsync(c => c.UserId == userId && c.IsDefault, ct)
            ?? throw ValidationFailedException.ForField(
                "card_required", "cardId", "Ödeme için önce bir kart ekleyin.");
    }

    /// <summary>Takes the amount from the card and adds the payment row (succeeded or failed); the caller saves.</summary>
    public async Task<Payment> ChargeAsync(
        Guid userId,
        PaymentCard card,
        PaymentKind kind,
        decimal amount,
        string description,
        string orderId,
        int? appointmentId,
        int? sessionId,
        CancellationToken ct)
    {
        var order = await OrderAsync(userId, orderId, amount, description, kind, ct);
        var result = await provider.ChargeAsync(Stored(card), order, ct);
        return Record(userId, kind, amount, order.Description, result, card, appointmentId, sessionId);
    }

    /// <summary>Holds the amount on the card; no payment row, since no money is taken yet.</summary>
    public async Task<ChargeResult> AuthorizeAsync(
        Guid userId, PaymentCard card, decimal amount, string description, string orderId, CancellationToken ct)
    {
        var order = await OrderAsync(userId, orderId, amount, description, PaymentKind.Charging, ct);
        return await provider.AuthorizeAsync(Stored(card), order, ct);
    }

    /// <summary>
    /// Takes the real amount from a hold and adds the payment row; the caller saves. The card
    /// only labels the row: a hold is captured even if the card was deleted meanwhile.
    /// </summary>
    public async Task<Payment> CaptureAsync(
        Guid userId, string holdReference, decimal amount, string description, PaymentCard? card, int sessionId, CancellationToken ct)
    {
        var result = await provider.CaptureAsync(holdReference, amount, ct);
        return Record(userId, PaymentKind.Charging, amount, description, result, card, appointmentId: null, sessionId);
    }

    public async Task<bool> ReleaseAsync(string holdReference, CancellationToken ct) =>
        (await provider.ReleaseAsync(holdReference, ct)).Succeeded;

    /// <summary>Refunds a succeeded payment in full; the caller saves.</summary>
    public async Task<bool> RefundAsync(Payment payment, CancellationToken ct)
    {
        if (payment.Status != PaymentStatus.Succeeded || payment.ProviderReference is null)
        {
            return false;
        }

        var result = await provider.RefundAsync(payment.ProviderReference, payment.Amount, ct);
        if (!result.Succeeded)
        {
            return false;
        }

        payment.Status = PaymentStatus.Refunded;
        payment.RefundedAt = clock.GetUtcNow();
        return true;
    }

    private async Task<PaymentOrder> OrderAsync(
        Guid userId, string orderId, decimal amount, string description, PaymentKind kind, CancellationToken ct)
    {
        var payer = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.Email })
            .SingleAsync(ct);
        return new PaymentOrder(
            orderId,
            amount,
            description.Length <= 250 ? description : description[..250],
            kind == PaymentKind.ReservationFee ? "Rezervasyon" : "Şarj",
            userId,
            payer.FullName,
            payer.Email ?? string.Empty);
    }

    private Payment Record(
        Guid userId, PaymentKind kind, decimal amount, string description, ChargeResult result, PaymentCard? card,
        int? appointmentId, int? sessionId)
    {
        var payment = new Payment
        {
            UserId = userId,
            Kind = kind,
            Amount = amount,
            Status = result.Succeeded ? PaymentStatus.Succeeded : PaymentStatus.Failed,
            AppointmentId = appointmentId,
            SessionId = sessionId,
            Description = description.Length <= 250 ? description : description[..250],
            CardId = card?.Id,
            CardBrand = card?.Brand,
            CardLast4 = card?.Last4,
            Provider = provider.Name,
            ProviderReference = result.Reference,
            FailureReason = result.FailureReason is { Length: > 250 } reason ? reason[..250] : result.FailureReason,
            CreatedAt = clock.GetUtcNow(),
        };
        db.Payments.Add(payment);
        return payment;
    }

    private static StoredCard Stored(PaymentCard card) => new(card.ProviderCustomerKey, card.ProviderToken);
}
