using Ramsha.Common.Domain;

namespace Ramsha.Jwt.Domain;

/// <summary>
/// Persisted JWT refresh token entity supporting expiration and revocation checks.
/// </summary>
public class RamshaRefreshToken : Entity<long>
{
    /// <summary>Gets the identifier of the user who owns this refresh token.</summary>
    public string UserId { get; internal set; }

    /// <summary>Gets the refresh token value.</summary>
    public string Token { get; internal set; }

    /// <summary>Gets the UTC expiration timestamp.</summary>
    public DateTime ExpiresOn { get; internal set; }

    /// <summary>Gets a value indicating whether the token has expired.</summary>
    public bool IsExpired => DateTime.UtcNow >= ExpiresOn;

    /// <summary>Gets the UTC timestamp when the token was issued.</summary>
    public DateTime CreatedOn { get; internal set; }

    /// <summary>Gets the UTC timestamp when the token was revoked, if revoked.</summary>
    public DateTime? RevokedOn { get; internal set; }

    /// <summary>Gets a value indicating whether the token has been revoked.</summary>
    public bool IsRevoked => RevokedOn is not null;

    /// <summary>Gets a value indicating whether the token is neither revoked nor expired.</summary>
    public bool IsActive => !IsRevoked && !IsExpired;
}
