using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EVCharge.Core.Auth;
using EVCharge.Core.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EVCharge.Infrastructure.Auth;

/// <summary>Creates access tokens (JWT) and refresh tokens. Persisting them is the caller's job.</summary>
public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    private readonly JwtOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public static SymmetricSecurityKey SigningKey(JwtOptions options) =>
        new(Convert.FromBase64String(options.SigningKey));

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(AppUser user, IEnumerable<string> roles)
    {
        var now = clock.GetUtcNow();
        var expires = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(roles.Select(role => new Claim("role", role)));
        if (user.OperatorId is { } operatorId)
        {
            claims.Add(new Claim(AppClaims.OperatorId, operatorId.ToString(), ClaimValueTypes.Integer32));
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(SigningKey(_options), SecurityAlgorithms.HmacSha256),
        });
        return (token, expires);
    }

    /// <summary>A new refresh token: the value goes to the client, the entity (hash only) to the database.</summary>
    public (string Value, RefreshToken Entity) CreateRefreshToken(Guid userId)
    {
        var now = clock.GetUtcNow();
        var value = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        return (value, new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(value),
            CreatedAt = now,
            ExpiresAt = now.AddDays(_options.RefreshTokenDays),
        });
    }

    public static string Hash(string refreshToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}
