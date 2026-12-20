using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Infrastructure.Payments;

/// <summary>
/// Saved cards. The number and CVC are validated, handed to the provider and dropped: they are
/// never stored or logged. Every query is scoped to the driver.
/// </summary>
public sealed class PaymentCardService(AppDbContext db, IPaymentProvider provider, TimeProvider clock) : IPaymentCardService
{
    public async Task<IReadOnlyList<PaymentCardDto>> ListAsync(Guid userId, CancellationToken ct)
    {
        var cards = await db.PaymentCards.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsDefault).ThenBy(c => c.CreatedAt).ThenBy(c => c.Id)
            .ToListAsync(ct);
        return cards.Select(ToDto).ToList();
    }

    public async Task<PaymentCardDto> AddAsync(Guid userId, AddCardRequest request, CancellationToken ct)
    {
        var number = new string(request.Number.Where(char.IsDigit).ToArray());
        if (number.Length is < 13 or > 19 || request.Number.Any(c => !char.IsDigit(c) && c != ' ' && c != '-')
            || !PassesLuhn(number))
        {
            throw ValidationFailedException.ForField("invalid_card_number", "number", "Geçerli bir kart numarası girin.");
        }

        var brand = BrandOf(number)
            ?? throw ValidationFailedException.ForField(
                "unsupported_card", "number", "Yalnızca Visa, Mastercard, Troy ve American Express kartları kabul edilir.");

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (request.ExpiryYear < today.Year || (request.ExpiryYear == today.Year && request.ExpiryMonth < today.Month))
        {
            throw ValidationFailedException.ForField("card_expired", "expiryMonth", "Kartın son kullanma tarihi geçmiş.");
        }

        await using var transaction = await db.BeginLockedAsync("cards", userId, ct);
        var count = await db.PaymentCards.CountAsync(c => c.UserId == userId, ct);
        if (count >= PaymentRules.MaxCardsPerDriver)
        {
            throw new ConflictException("card_limit", $"En fazla {PaymentRules.MaxCardsPerDriver} kart kaydedebilirsiniz.");
        }

        // All of a driver's cards sit under one customer at the provider.
        var customerKey = await db.PaymentCards.Where(c => c.UserId == userId && c.ProviderCustomerKey != null)
            .Select(c => c.ProviderCustomerKey).FirstOrDefaultAsync(ct);
        var email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleAsync(ct);
        var tokenization = await provider.SaveCardAsync(
            new CardDetails(request.Holder.Trim(), number, request.ExpiryMonth, request.ExpiryYear, request.Cvc),
            new CardOwner(userId, email ?? string.Empty, customerKey), ct);
        if (!tokenization.Succeeded || tokenization.Token is null)
        {
            throw new PaymentFailedException("card_rejected", tokenization.FailureReason ?? "Kart kaydedilemedi.");
        }

        var card = new PaymentCard
        {
            UserId = userId,
            Holder = request.Holder.Trim().ToUpperInvariant(),
            Brand = brand,
            Last4 = number[^4..],
            ExpiryMonth = request.ExpiryMonth,
            ExpiryYear = request.ExpiryYear,
            ProviderToken = tokenization.Token,
            ProviderCustomerKey = tokenization.CustomerKey,
            IsDefault = count == 0,
            CreatedAt = clock.GetUtcNow(),
        };
        db.PaymentCards.Add(card);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToDto(card);
    }

    public async Task DeleteAsync(Guid userId, int cardId, CancellationToken ct)
    {
        await using var transaction = await db.BeginLockedAsync("cards", userId, ct);
        var card = await FindAsync(userId, cardId, ct);
        db.PaymentCards.Remove(card);
        await db.SaveChangesAsync(ct);

        if (card.IsDefault)
        {
            var next = await db.PaymentCards.Where(c => c.UserId == userId)
                .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).FirstOrDefaultAsync(ct);
            if (next is not null)
            {
                next.IsDefault = true;
                await db.SaveChangesAsync(ct);
            }
        }

        await transaction.CommitAsync(ct);
        await provider.DeleteCardAsync(new StoredCard(card.ProviderCustomerKey, card.ProviderToken), ct);
    }

    public async Task<PaymentCardDto> SetDefaultAsync(Guid userId, int cardId, CancellationToken ct)
    {
        await using var transaction = await db.BeginLockedAsync("cards", userId, ct);
        var card = await FindAsync(userId, cardId, ct);
        if (!card.IsDefault)
        {
            await db.PaymentCards.Where(c => c.UserId == userId && c.IsDefault)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDefault, false), ct);
            card.IsDefault = true;
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return ToDto(card);
    }

    private async Task<PaymentCard> FindAsync(Guid userId, int cardId, CancellationToken ct) =>
        await db.PaymentCards.SingleOrDefaultAsync(c => c.Id == cardId && c.UserId == userId, ct)
        ?? throw new NotFoundException("card_not_found", "Kart bulunamadı.");

    /// <summary>The brand from the card's leading digits (its BIN range).</summary>
    public static CardBrand? BrandOf(string number)
    {
        if (number.StartsWith("9792", StringComparison.Ordinal))
        {
            return CardBrand.Troy;
        }

        if (number[0] == '4')
        {
            return CardBrand.Visa;
        }

        if (number.Length >= 2 && number[..2] is "34" or "37")
        {
            return CardBrand.Amex;
        }

        var two = int.Parse(number[..2]);
        var four = int.Parse(number[..4]);
        return two is >= 51 and <= 55 || four is >= 2221 and <= 2720 ? CardBrand.Mastercard : null;
    }

    /// <summary>The check digit every real card number satisfies; catches typos.</summary>
    public static bool PassesLuhn(string digits)
    {
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var digit = digits[digits.Length - 1 - i] - '0';
            if (i % 2 == 1)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
        }

        return sum % 10 == 0;
    }

    private static PaymentCardDto ToDto(PaymentCard c) =>
        new(c.Id, c.Holder, c.Brand, c.Last4, c.ExpiryMonth, c.ExpiryYear, c.IsDefault);
}
