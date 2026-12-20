using System.ComponentModel.DataAnnotations;
using EVCharge.Core.Auth;

namespace EVCharge.Core.Accounts;

public sealed record UpdateProfileRequest
{
    [Required(ErrorMessage = "Ad soyad gerekli.")]
    [StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    public string FullName { get; init; } = string.Empty;

    [Required(ErrorMessage = "E-posta gerekli.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(254, ErrorMessage = "E-posta adresi çok uzun.")]
    public string Email { get; init; } = string.Empty;

    [Phone(ErrorMessage = "Geçerli bir telefon numarası girin.")]
    [StringLength(20, ErrorMessage = "Telefon numarası çok uzun.")]
    public string? Phone { get; init; }
}

public sealed record ChangePasswordRequest
{
    [Required(ErrorMessage = "Mevcut şifre gerekli.")]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre gerekli.")]
    [StringLength(PasswordRules.MaxLength, MinimumLength = PasswordRules.MinLength,
        ErrorMessage = PasswordRules.LengthMessage)]
    public string NewPassword { get; init; } = string.Empty;
}

/// <summary>Deleting the account asks for the password again.</summary>
public sealed record DeleteAccountRequest
{
    [Required(ErrorMessage = "Şifre gerekli.")]
    public string Password { get; init; } = string.Empty;
}

public sealed record UserSettings(
    bool PushNotifications,
    bool CampaignEmails,
    bool SmsNotifications,
    bool UseLocation);

/// <summary>Only the settings that are given change.</summary>
public sealed record UpdateSettingsRequest(
    bool? PushNotifications,
    bool? CampaignEmails,
    bool? SmsNotifications,
    bool? UseLocation);

public interface IAccountService
{
    Task<UserProfile> GetProfileAsync(Guid userId, CancellationToken ct);
    Task<UserProfile> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct);

    /// <summary>Signs every device out and returns fresh tokens for the current one.</summary>
    Task<AuthResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct);

    Task DeleteAsync(Guid userId, string password, CancellationToken ct);

    Task<UserSettings> GetSettingsAsync(Guid userId, CancellationToken ct);
    Task<UserSettings> UpdateSettingsAsync(Guid userId, UpdateSettingsRequest request, CancellationToken ct);
}
