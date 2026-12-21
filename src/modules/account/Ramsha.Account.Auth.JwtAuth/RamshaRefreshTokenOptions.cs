using Microsoft.AspNetCore.Http;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Configuration options for refresh token lifetime and cookie security attributes.
/// </summary>
public class RamshaRefreshTokenOptions
{
    /// <summary>Gets or sets the lifetime of newly created refresh tokens.</summary>
    public TimeSpan Expiration { get; set; } = TimeSpan.FromDays(30);

    /// <summary>Gets or sets cookie attributes applied when persisting the refresh token cookie.</summary>
    public RefreshTokenCookieOptions CookieOptions { get; set; } = new();
}

/// <summary>
/// Security settings applied to the HTTP-only refresh token cookie.
/// </summary>
public class RefreshTokenCookieOptions
{
    /// <summary>Gets or sets the cookie SameSite policy.</summary>
    public SameSiteMode SameSite { get; set; } = SameSiteMode.Lax;

    /// <summary>Gets or sets whether the cookie requires HTTPS transport.</summary>
    public bool Secure { get; set; } = true;
}
