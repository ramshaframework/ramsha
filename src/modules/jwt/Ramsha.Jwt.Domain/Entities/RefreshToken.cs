using Ramsha.Common.Domain;

namespace Ramsha.Jwt.Domain;

/// <summary>
/// Persisted JWT refresh token entity supporting expiration and revocation checks.
/// </summary>
public class RamshaRefreshToken : Entity<long>
{
    private string _token = default!;
    private string? _issuedToken;

    /// <summary>Gets the identifier of the user who owns this refresh token.</summary>
    public string UserId { get; internal set; }

    /// <summary>Gets the raw token for a newly issued instance; reloaded instances expose only the stored digest (or legacy value).</summary>
    public string Token
    {
        get => _issuedToken ?? _token;
        internal set
        {
            _token = value;
            _issuedToken = null;
        }
    }

    /// <summary>Gets whether the persisted value is a supported SHA-256 digest.</summary>
    public bool IsTokenHashed => RefreshTokenHash.IsHash(_token);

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

    public void RevokeAt(DateTime? dateTime)
    {
        RevokedOn = dateTime;
    }

    /// <summary>Checks a presented bearer token against the stored digest or legacy value.</summary>
    public bool Matches(string token) => RefreshTokenHash.Matches(_token, token);

    /// <summary>Upgrades a matching legacy value to a digest; returns whether storage changed.</summary>
    public bool UpgradeLegacyToken(string token)
    {
        if (IsTokenHashed || !Matches(token))
        {
            return false;
        }

        _token = RefreshTokenHash.Hash(token);
        _issuedToken = token;
        return true;
    }

    internal void SetIssuedToken(string token)
    {
        if (RefreshTokenHash.IsHash(token))
        {
            throw new ArgumentException("A refresh token cannot itself be a stored digest.", nameof(token));
        }

        _token = RefreshTokenHash.Hash(token);
        _issuedToken = token;
    }
}
