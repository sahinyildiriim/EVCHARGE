namespace EVCharge.Core.Entities;

/// <summary>
/// A long-lived token that buys a new access token. Only its SHA-256 hash is stored, and each
/// use replaces it with a new one (rotation). A token presented again after it was replaced
/// means it leaked, so every token of the user is revoked.
/// </summary>
public class RefreshToken
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>The token that replaced this one when it was used.</summary>
    public long? ReplacedById { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
