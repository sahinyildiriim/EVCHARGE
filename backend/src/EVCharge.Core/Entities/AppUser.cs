using Microsoft.AspNetCore.Identity;

namespace EVCharge.Core.Entities;

/// <summary>
/// A person who signs in: a driver, a station operator's manager or a platform admin.
/// Email doubles as the Identity user name.
/// </summary>
public class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;

    /// <summary>Set for managers: the business whose stations they run.</summary>
    public int? OperatorId { get; set; }
    public Operator? Operator { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the user accepted the terms of use and the KVKK notice at sign-up.</summary>
    public DateTimeOffset TermsAcceptedAt { get; set; }

    // Notification and privacy preferences, edited on the settings screen.
    public bool PushNotifications { get; set; } = true;
    public bool CampaignEmails { get; set; }
    public bool SmsNotifications { get; set; } = true;
    public bool UseLocation { get; set; } = true;

    public List<RefreshToken> RefreshTokens { get; set; } = [];
}
