using EVCharge.Core.Accounts;
using EVCharge.Core.Bookings;
using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace EVCharge.Infrastructure.Accounts;

public sealed class RfidCardService(AppDbContext db, TimeProvider clock) : IRfidCardService
{
    public async Task<IReadOnlyList<RfidCardDto>> ListAsync(Guid userId, CancellationToken ct)
    {
        var cards = await db.RfidCards.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
            .ToListAsync(ct);
        return cards.Select(ToDto).ToList();
    }

    public async Task<RfidCardDto> AddAsync(Guid userId, SaveRfidCardRequest request, CancellationToken ct)
    {
        var uid = NormalizeUid(request.Uid);

        await using var transaction = await db.BeginLockedAsync("rfid", userId, ct);
        if (await db.RfidCards.CountAsync(c => c.UserId == userId, ct) >= RfidRules.MaxPerDriver)
        {
            throw new ConflictException("rfid_limit", $"En fazla {RfidRules.MaxPerDriver} RFID kart tanımlayabilirsiniz.");
        }

        var card = new RfidCard { UserId = userId, Name = request.Name.Trim(), Uid = uid, CreatedAt = clock.GetUtcNow() };
        db.RfidCards.Add(card);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("rfid_taken", "Bu kart zaten bir hesaba tanımlı.");
        }

        await transaction.CommitAsync(ct);
        return ToDto(card);
    }

    public async Task<RfidCardDto> UpdateAsync(Guid userId, int cardId, UpdateRfidCardRequest request, CancellationToken ct)
    {
        var card = await FindAsync(userId, cardId, ct);
        if (request.Name is { } name)
        {
            card.Name = string.IsNullOrWhiteSpace(name)
                ? throw ValidationFailedException.ForField("validation_failed", "name", "Kart adı boş olamaz.")
                : name.Trim();
        }

        card.IsActive = request.IsActive ?? card.IsActive;
        await db.SaveChangesAsync(ct);
        return ToDto(card);
    }

    public async Task DeleteAsync(Guid userId, int cardId, CancellationToken ct)
    {
        db.RfidCards.Remove(await FindAsync(userId, cardId, ct));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>"04 a2:1b-9c" → "04A21B9C". A UID is 4, 7 or 10 bytes.</summary>
    public static string NormalizeUid(string input)
    {
        var hex = new string(input.Where(c => c is not (' ' or ':' or '-')).ToArray()).ToUpperInvariant();
        if (hex.Length is not (8 or 14 or 20) || !hex.All(Uri.IsHexDigit))
        {
            throw ValidationFailedException.ForField("invalid_rfid_uid", "uid",
                "Kart numarası 4, 7 ya da 10 baytlık onaltılık bir değer olmalı (ör. 04 A2 1B 9C).");
        }

        return hex;
    }

    private async Task<RfidCard> FindAsync(Guid userId, int cardId, CancellationToken ct) =>
        await db.RfidCards.SingleOrDefaultAsync(c => c.Id == cardId && c.UserId == userId, ct)
        ?? throw new NotFoundException("rfid_not_found", "RFID kart bulunamadı.");

    private static RfidCardDto ToDto(RfidCard c) =>
        new(c.Id, c.Name, string.Join(' ', c.Uid.Chunk(2).Select(pair => new string(pair))), c.IsActive, c.CreatedAt);
}

public sealed class SupportRequestService(
    AppDbContext db,
    IEmailSender email,
    TimeProvider clock,
    ILogger<SupportRequestService> logger) : ISupportRequestService
{
    public async Task<IReadOnlyList<SupportRequestDto>> ListAsync(Guid userId, CancellationToken ct)
    {
        var requests = await db.SupportRequests.AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(100)
            .ToListAsync(ct);
        return requests.Select(ToDto).ToList();
    }

    public async Task<SupportRequestDto> CreateAsync(Guid userId, CreateSupportRequest request, CancellationToken ct)
    {
        if (request.SessionId is { } sessionId
            && !await db.ChargingSessions.AnyAsync(s => s.Id == sessionId && s.UserId == userId, ct))
        {
            throw new NotFoundException("session_not_found", "Şarj oturumu bulunamadı.");
        }

        if (request.AppointmentId is { } appointmentId
            && !await db.Appointments.AnyAsync(a => a.Id == appointmentId && a.UserId == userId, ct))
        {
            throw new NotFoundException("appointment_not_found", "Randevu bulunamadı.");
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.BeginLockedAsync("support", userId, ct);
        var since = now.AddDays(-1);
        if (await db.SupportRequests.CountAsync(r => r.UserId == userId && r.CreatedAt > since, ct) >= SupportRules.MaxPerDay)
        {
            throw new ConflictException("support_limit",
                "Bugün çok sayıda talep gönderdiniz. Mevcut talepleriniz yanıtlanınca size dönüş yapılacak.");
        }

        var created = new SupportRequest
        {
            UserId = userId,
            Topic = request.Topic!.Value,
            Message = request.Message.Trim(),
            SessionId = request.SessionId,
            AppointmentId = request.AppointmentId,
            CreatedAt = now,
        };
        db.SupportRequests.Add(created);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var dto = ToDto(created);
        var to = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleOrDefaultAsync(ct);
        if (to is not null)
        {
            try
            {
                await email.SendAsync(to, $"Destek talebiniz alındı ({dto.Reference})",
                    $"Merhaba,\n\n{dto.Reference} numaralı destek talebiniz bize ulaştı. " +
                    "Ekibimiz en kısa sürede size dönüş yapacak.\n\nEVCharge Destek", ct);
            }
            catch (Exception ex)
            {
                // The request is saved; a failed confirmation must not make the driver send it again.
                logger.LogWarning(ex, "Could not send the confirmation for support request {Id}", created.Id);
            }
        }

        return dto;
    }

    private static SupportRequestDto ToDto(SupportRequest r) =>
        new(r.Id, $"DT-{r.Id:D6}", r.Topic, r.Message, r.SessionId, r.AppointmentId, r.Status, r.CreatedAt);
}

public sealed class BillingProfileService(AppDbContext db, TimeProvider clock) : IBillingProfileService
{
    public async Task<BillingProfileDto?> GetAsync(Guid userId, CancellationToken ct)
    {
        var profile = await db.BillingProfiles.AsNoTracking().SingleOrDefaultAsync(b => b.UserId == userId, ct);
        return profile is null ? null : ToDto(profile);
    }

    public async Task<BillingProfileDto> SaveAsync(Guid userId, SaveBillingProfileRequest request, CancellationToken ct)
    {
        var type = request.Type!.Value;
        var taxId = new string(request.TaxId.Where(c => !char.IsWhiteSpace(c)).ToArray());
        var (digits, field) = type == BillingType.Individual ? (11, "T.C. kimlik numarası") : (10, "Vergi numarası");
        if (taxId.Length != digits || !taxId.All(char.IsAsciiDigit))
        {
            throw ValidationFailedException.ForField("invalid_tax_id", "taxId", $"{field} {digits} haneli olmalı.");
        }

        var taxOffice = string.IsNullOrWhiteSpace(request.TaxOffice) ? null : request.TaxOffice.Trim();
        if (type == BillingType.Corporate && taxOffice is null)
        {
            throw ValidationFailedException.ForField("tax_office_required", "taxOffice", "Kurumsal fatura için vergi dairesi gerekli.");
        }

        var profile = await db.BillingProfiles.SingleOrDefaultAsync(b => b.UserId == userId, ct);
        if (profile is null)
        {
            profile = new BillingProfile { UserId = userId };
            db.BillingProfiles.Add(profile);
        }

        profile.Type = type;
        profile.Name = request.Name.Trim();
        profile.TaxId = taxId;
        profile.TaxOffice = type == BillingType.Corporate ? taxOffice : null;
        profile.Address = request.Address.Trim();
        profile.UpdatedAt = clock.GetUtcNow();

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two first saves at once: the other one won; this one updates it.
            db.ChangeTracker.Clear();
            return await SaveAsync(userId, request, ct);
        }

        return ToDto(profile);
    }

    private static BillingProfileDto ToDto(BillingProfile b) => new(b.Type, b.Name, b.TaxId, b.TaxOffice, b.Address, b.UpdatedAt);
}

public sealed class StatisticsService(AppDbContext db, IOptions<BookingOptions> options, TimeProvider clock) : IStatisticsService
{
    public async Task<ChargingStatistics> GetAsync(Guid userId, int months, CancellationToken ct)
    {
        months = Math.Clamp(months, 1, 24);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
        var localNow = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone);
        var firstMonth = new DateTime(localNow.Year, localNow.Month, 1).AddMonths(-(months - 1));
        var from = new DateTimeOffset(firstMonth, zone.GetUtcOffset(firstMonth)).ToUniversalTime();

        var sessions = await db.ChargingSessions.AsNoTracking()
            .Where(s => s.UserId == userId && s.Status == ChargingSessionStatus.Completed && s.StartedAt >= from)
            .Select(s => new { s.StartedAt, s.EnergyKwh, s.Amount, s.DiscountAmount })
            .ToListAsync(ct);

        var byMonth = sessions.ToLookup(s =>
        {
            var local = TimeZoneInfo.ConvertTime(s.StartedAt, zone);
            return (local.Year, local.Month);
        });

        var list = Enumerable.Range(0, months).Select(i =>
        {
            var month = firstMonth.AddMonths(i);
            var rows = byMonth[(month.Year, month.Month)].ToList();
            var energy = rows.Sum(r => r.EnergyKwh ?? 0);
            var amount = rows.Sum(r => r.Amount ?? 0);
            return new MonthlyStatistics(month.Year, month.Month, energy, amount, rows.Count, AveragePrice(amount, energy));
        }).ToList();

        var totalEnergy = list.Sum(m => m.EnergyKwh);
        var totalAmount = list.Sum(m => m.Amount);
        return new ChargingStatistics(
            list, totalEnergy, totalAmount, list.Sum(m => m.SessionCount), AveragePrice(totalAmount, totalEnergy),
            sessions.Sum(s => s.DiscountAmount ?? 0));
    }

    /// <summary>What a kWh actually cost the driver, discounts included.</summary>
    private static decimal? AveragePrice(decimal amount, decimal energy) =>
        energy > 0 ? Math.Round(amount / energy, 2, MidpointRounding.AwayFromZero) : null;
}
