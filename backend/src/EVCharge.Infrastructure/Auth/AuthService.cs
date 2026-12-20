using EVCharge.Core.Auth;
using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EVCharge.Infrastructure.Auth;

public sealed class AuthService(
    AppDbContext db,
    UserManager<AppUser> users,
    SessionService sessions,
    IEmailSender email,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    private static UnauthorizedException InvalidCredentials =>
        new("invalid_credentials", "E-posta veya şifre hatalı.");

    private static UnauthorizedException SessionExpired =>
        new("invalid_refresh_token", "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.");

    // Checked against when the e-mail is unknown, so that a wrong e-mail takes as long as a
    // wrong password and response times do not reveal which accounts exist.
    private static readonly string DummyHash = new PasswordHasher<AppUser>().HashPassword(new AppUser(), "dummy-password");

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        if (!request.AcceptTerms)
        {
            throw ValidationFailedException.ForField(
                "terms_not_accepted", "acceptTerms", "Devam etmek için kullanım koşullarını kabul edin.");
        }

        var emailAddress = request.Email.Trim();
        if (await users.FindByEmailAsync(emailAddress) is not null)
        {
            throw EmailTaken();
        }

        var now = clock.GetUtcNow();
        var user = new AppUser
        {
            UserName = emailAddress,
            Email = emailAddress,
            FullName = request.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            CreatedAt = now,
            TermsAcceptedAt = now,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            IdentityCheck.ThrowIfFailed(await users.CreateAsync(user, request.Password), "password");
            IdentityCheck.ThrowIfFailed(await users.AddToRoleAsync(user, Roles.Driver));
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Another request registered the same e-mail between the check and the insert.
            throw EmailTaken();
        }

        var (response, _) = await sessions.IssueAsync(user, ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("User {UserId} registered", user.Id);
        return response;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            new PasswordHasher<AppUser>().VerifyHashedPassword(new AppUser(), DummyHash, request.Password);
            throw InvalidCredentials;
        }

        await EnsureNotLockedOutAsync(user);
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            await EnsureNotLockedOutAsync(user);
            throw InvalidCredentials;
        }

        await users.ResetAccessFailedCountAsync(user);
        var (response, _) = await sessions.IssueAsync(user, ct);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null)
        {
            throw SessionExpired;
        }

        var now = clock.GetUtcNow();
        if (stored.ReplacedById is not null)
        {
            // This token was already exchanged once: someone else holds a copy of it.
            logger.LogWarning("Reused refresh token {TokenId} of user {UserId}; revoking all sessions",
                stored.Id, stored.UserId);
            await sessions.RevokeAllAsync(stored.UserId, ct);
            throw SessionExpired;
        }

        if (!stored.IsActive(now))
        {
            throw SessionExpired;
        }

        var user = await users.FindByIdAsync(stored.UserId.ToString());
        if (user is null)
        {
            throw SessionExpired;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Revoke only if still active: of two requests racing with the same token, one wins.
        var revoked = await db.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        if (revoked == 0)
        {
            throw SessionExpired;
        }

        var (response, replacement) = await sessions.IssueAsync(user, ct);
        await db.RefreshTokens
            .Where(t => t.Id == stored.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedById, replacement.Id), ct);

        await transaction.CommitAsync(ct);
        return response;
    }

    public Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.Hash(refreshToken);
        var now = clock.GetUtcNow();
        return db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    public async Task ForgotPasswordAsync(string emailAddress, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is null)
        {
            logger.LogInformation("Password reset asked for an unknown e-mail");
            return;
        }

        // A 6-digit code that stays valid for a few minutes (Identity's e-mail TOTP provider).
        var code = await users.GeneratePasswordResetTokenAsync(user);
        await email.SendAsync(
            user.Email!,
            "EVCharge şifre sıfırlama kodu",
            $"""
            Merhaba {user.FullName},

            Şifrenizi sıfırlamak için kodunuz: {code}

            Kod birkaç dakika geçerlidir. Bu isteği siz yapmadıysanız bu e-postayı yok sayabilirsiniz.
            """,
            ct);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var invalidCode = ValidationFailedException.ForField(
            "invalid_reset_code", "token", "Kod geçersiz ya da süresi dolmuş.");

        var user = await users.FindByEmailAsync(request.Email.Trim()) ?? throw invalidCode;
        await EnsureNotLockedOutAsync(user);

        var result = await users.ResetPasswordAsync(user, request.Token.Trim(), request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
            {
                // Wrong guesses count towards the lockout, so the 6-digit code cannot be brute-forced.
                await users.AccessFailedAsync(user);
                throw invalidCode;
            }

            IdentityCheck.ThrowIfFailed(result, "newPassword");
        }

        await users.ResetAccessFailedCountAsync(user);
        await sessions.RevokeAllAsync(user.Id, ct);
        logger.LogInformation("User {UserId} reset their password", user.Id);
    }

    private async Task EnsureNotLockedOutAsync(AppUser user)
    {
        if (await users.IsLockedOutAsync(user))
        {
            throw new LockedException(
                "account_locked", "Çok fazla hatalı deneme yapıldı. Birkaç dakika sonra tekrar deneyin.");
        }
    }

    private static ConflictException EmailTaken() =>
        new("email_taken", "Bu e-posta adresiyle kayıtlı bir hesap var.");
}
