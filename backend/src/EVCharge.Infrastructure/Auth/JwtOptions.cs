using System.ComponentModel.DataAnnotations;

namespace EVCharge.Infrastructure.Auth;

/// <summary>The "Jwt" configuration section. The signing key comes from user-secrets or the environment.</summary>
public sealed class JwtOptions
{
    public const string Section = "Jwt";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>HMAC-SHA256 key: at least 32 bytes of random data, base64-encoded.</summary>
    [Required]
    [MinLength(44, ErrorMessage = "Jwt:SigningKey must be at least 32 bytes, base64-encoded.")]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 120)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 365)]
    public int RefreshTokenDays { get; set; } = 30;
}
