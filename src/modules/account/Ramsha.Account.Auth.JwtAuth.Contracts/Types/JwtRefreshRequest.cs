namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Request payload for exchanging a refresh token for a new JWT access token.
/// </summary>
public class RamshaJwtRefreshRequest
{
    /// <summary>Gets or sets the refresh token (falls back to the refresh cookie when omitted).</summary>
    public string? RefreshToken { get; set; }

    /// <summary>Gets or sets the optional previous access token (retained for compatibility only).</summary>
    public string? OldAccessToken { get; set; }
}
