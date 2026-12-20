using EVCharge.Core.Payments;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Infrastructure.Payments;

public sealed class PaymentHistoryService(AppDbContext db) : IPaymentHistoryService
{
    public async Task<IReadOnlyList<PaymentDto>> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct) =>
        await db.Payments.AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Skip((Math.Max(page, 1) - 1) * Math.Clamp(pageSize, 1, 100))
            .Take(Math.Clamp(pageSize, 1, 100))
            .Select(p => new PaymentDto(
                p.Id, p.Kind, p.Amount, p.Currency, p.Status, p.Description, p.CardBrand, p.CardLast4,
                p.DiscountAmount, p.CampaignCode,
                p.AppointmentId, p.SessionId, p.FailureReason, p.CreatedAt, p.RefundedAt))
            .ToListAsync(ct);
}
