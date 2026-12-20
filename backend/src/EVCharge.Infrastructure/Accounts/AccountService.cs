using EVCharge.Core.Accounts;
using EVCharge.Core.Auth;
using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Infrastructure.Auth;
using EVCharge.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EVCharge.Infrastructure.Accounts;

public sealed class AccountService(
    UserManager<AppUser> users,
    SessionService sessions,
    AppDbContext db,
    IPaymentProvider payments,
    ILogger<AccountService> logger) : IAccountService
{
    public async Task<UserProfile> GetProfileAsync(Guid userId, CancellationToken ct)
    {
        var user = await FindAsync(userId);
        return SessionService.ToProfile(user, await users.GetRolesAsync(user));
    }

    public async Task<UserProfile> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await FindAsync(userId);
        var emailAddress = request.Email.Trim();

        if (!string.Equals(user.Email, emailAddress, StringComparison.OrdinalIgnoreCase)
            && await users.FindByEmailAsync(emailAddress) is not null)
        {
            throw new ConflictException("email_taken", "Bu e-posta adresiyle kayıtlı bir hesap var.");
        }

        user.FullName = request.FullName.Trim();
        user.Email = emailAddress;
        user.UserName = emailAddress;
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        // UpdateAsync normalizes the e-mail and user name and checks they are still unique.
        IdentityCheck.ThrowIfFailed(await users.UpdateAsync(user), "email");
        return SessionService.ToProfile(user, await users.GetRolesAsync(user));
    }

    public async Task<AuthResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await FindAsync(userId);
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
        {
            throw ValidationFailedException.ForField("wrong_password", "currentPassword", "Mevcut şifre hatalı.");
        }

        IdentityCheck.ThrowIfFailed(result, "newPassword");

        await sessions.RevokeAllAsync(user.Id, ct);
        var (response, _) = await sessions.IssueAsync(user, ct);
        logger.LogInformation("User {UserId} changed their password", user.Id);
        return response;
    }

    public async Task DeleteAsync(Guid userId, string password, CancellationToken ct)
    {
        var user = await FindAsync(userId);
        if (!await users.CheckPasswordAsync(user, password))
        {
            throw ValidationFailedException.ForField("wrong_password", "password", "Şifre hatalı.");
        }

        // A charge in progress holds money on a card and still has to be paid.
        if (await db.ChargingSessions.AnyAsync(s => s.UserId == userId
                && (s.Status == ChargingSessionStatus.Active || s.PaymentStatus != SessionPaymentStatus.Paid), ct))
        {
            throw new ConflictException("open_charging_session",
                "Devam eden ya da ödenmemiş bir şarjınız varken hesabınız silinemez.");
        }

        var cards = await db.PaymentCards.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => new StoredCard(c.ProviderCustomerKey, c.ProviderToken))
            .ToListAsync(ct);

        // Refresh tokens, roles and the user's other rows go with it (cascading deletes);
        // payment records stay, detached from the account.
        IdentityCheck.ThrowIfFailed(await users.DeleteAsync(user));

        // The cards stored at the payment provider go too.
        foreach (var card in cards)
        {
            await payments.DeleteCardAsync(card, CancellationToken.None);
        }
        logger.LogInformation("User {UserId} deleted their account", userId);
    }

    public async Task<UserSettings> GetSettingsAsync(Guid userId, CancellationToken ct) =>
        ToSettings(await FindAsync(userId));

    public async Task<UserSettings> UpdateSettingsAsync(Guid userId, UpdateSettingsRequest request, CancellationToken ct)
    {
        var user = await FindAsync(userId);
        user.PushNotifications = request.PushNotifications ?? user.PushNotifications;
        user.CampaignEmails = request.CampaignEmails ?? user.CampaignEmails;
        user.SmsNotifications = request.SmsNotifications ?? user.SmsNotifications;
        user.UseLocation = request.UseLocation ?? user.UseLocation;

        IdentityCheck.ThrowIfFailed(await users.UpdateAsync(user));
        return ToSettings(user);
    }

    /// <summary>
    /// The signed-in user. A valid access token can outlive its account by a few minutes,
    /// so a missing user means "sign in again".
    /// </summary>
    private async Task<AppUser> FindAsync(Guid userId) =>
        await users.FindByIdAsync(userId.ToString())
        ?? throw new UnauthorizedException("account_missing", "Hesap bulunamadı. Lütfen tekrar giriş yapın.");

    private static UserSettings ToSettings(AppUser user) => new(
        user.PushNotifications,
        user.CampaignEmails,
        user.SmsNotifications,
        user.UseLocation);
}
