using System.ComponentModel.DataAnnotations;

namespace EVCharge.Core.Auth;

/// <summary>Limits shared by every request that takes a password.</summary>
public static class PasswordRules
{
    /// <summary>Matches the mobile app's register screen.</summary>
    public const int MinLength = 8;
    public const int MaxLength = 128;
    public const string LengthMessage = "Şifre en az 8 karakter olmalı.";
}

public sealed record RegisterRequest
{
    [Required(ErrorMessage = "Ad soyad gerekli.")]
    [StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    public string FullName { get; init; } = string.Empty;

    [Required(ErrorMessage = "E-posta gerekli.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(254, ErrorMessage = "E-posta adresi çok uzun.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Şifre gerekli.")]
    [StringLength(PasswordRules.MaxLength, MinimumLength = PasswordRules.MinLength,
        ErrorMessage = PasswordRules.LengthMessage)]
    public string Password { get; init; } = string.Empty;

    [Phone(ErrorMessage = "Geçerli bir telefon numarası girin.")]
    [StringLength(20, ErrorMessage = "Telefon numarası çok uzun.")]
    public string? Phone { get; init; }

    /// <summary>The terms of use and the KVKK notice must be accepted to sign up.</summary>
    public bool AcceptTerms { get; init; }
}

public sealed record LoginRequest
{
    [Required(ErrorMessage = "E-posta gerekli.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Şifre gerekli.")]
    public string Password { get; init; } = string.Empty;
}

public sealed record RefreshRequest
{
    [Required(ErrorMessage = "Yenileme anahtarı gerekli.")]
    public string RefreshToken { get; init; } = string.Empty;
}

public sealed record ForgotPasswordRequest
{
    [Required(ErrorMessage = "E-posta gerekli.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    public string Email { get; init; } = string.Empty;
}

public sealed record ResetPasswordRequest
{
    [Required(ErrorMessage = "E-posta gerekli.")]
    public string Email { get; init; } = string.Empty;

    /// <summary>The code from the reset e-mail.</summary>
    [Required(ErrorMessage = "Sıfırlama kodu gerekli.")]
    public string Token { get; init; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre gerekli.")]
    [StringLength(PasswordRules.MaxLength, MinimumLength = PasswordRules.MinLength,
        ErrorMessage = PasswordRules.LengthMessage)]
    public string NewPassword { get; init; } = string.Empty;
}

/// <summary>What a client needs after signing in: both tokens and who signed in.</summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserProfile User);

public sealed record UserProfile(
    Guid Id,
    string FullName,
    string Email,
    string? Phone,
    IReadOnlyList<string> Roles,
    int? OperatorId);

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct);

    /// <summary>Revokes the refresh token; unknown tokens are ignored.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken ct);

    /// <summary>Sends a reset code if the account exists; never says whether it does.</summary>
    Task ForgotPasswordAsync(string email, CancellationToken ct);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct);
}
