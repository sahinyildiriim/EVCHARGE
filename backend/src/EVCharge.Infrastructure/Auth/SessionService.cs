using EVCharge.Core.Auth;
using EVCharge.Core.Entities;
using EVCharge.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Infrastructure.Auth;

/// <summary>Opens and closes a user's sessions: token pairs and the refresh tokens behind them.</summary>
public sealed class SessionService(
    AppDbContext db,
    UserManager<AppUser> users,
    TokenService tokens,
    TimeProvider clock)
{
    /// <summary>Issues an access token and a stored refresh token for <paramref name="user"/>.</summary>
    public async Task<(AuthResponse Response, RefreshToken Stored)> IssueAsync(AppUser user, CancellationToken ct)
    {
        var roles = await users.GetRolesAsync(user);
        var (accessToken, accessExpires) = tokens.CreateAccessToken(user, roles);
        var (refreshValue, refreshEntity) = tokens.CreateRefreshToken(user.Id);

        db.RefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(ct);

        var response = new AuthResponse(
            accessToken,
            accessExpires,
            refreshValue,
            refreshEntity.ExpiresAt,
            ToProfile(user, roles));
        return (response, refreshEntity);
    }

    /// <summary>Signs the user out everywhere. Access tokens already issued run out on their own.</summary>
    public Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    public static UserProfile ToProfile(AppUser user, IEnumerable<string> roles) => new(
        user.Id,
        user.FullName,
        user.Email ?? string.Empty,
        user.PhoneNumber,
        roles.Order().ToList(),
        user.OperatorId);
}
