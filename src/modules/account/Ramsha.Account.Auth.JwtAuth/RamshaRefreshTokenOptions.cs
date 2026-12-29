using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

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

    /// <summary>
    /// Gets or sets whether newly issued refresh tokens are also returned in the JSON response.
    /// Disabled by default so the HTTP-only cookie remains the only browser-accessible token channel;
    /// enable only for clients that cannot use cookies, because exposing the token weakens XSS protection.
    /// </summary>
    public bool ReturnRefreshTokenInResponse { get; set; }

    /// <summary>Validates refresh token lifetime and cookie configuration.</summary>
    public void Validate()
    {
        if (Expiration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(Expiration), "Refresh token expiration must be positive.");
        }

        if (CookieOptions is null)
        {
            throw new ArgumentNullException(nameof(CookieOptions));
        }

        if (!Enum.IsDefined(CookieOptions.SameSite))
        {
            throw new ArgumentOutOfRangeException(nameof(CookieOptions.SameSite), "Refresh token cookie SameSite must be a valid value.");
        }
    }
}

internal sealed class RamshaRefreshTokenOptionsValidator : IValidateOptions<RamshaRefreshTokenOptions>
{
    public ValidateOptionsResult Validate(string? name, RamshaRefreshTokenOptions options)
    {
        try
        {
            options.Validate();
            return ValidateOptionsResult.Success;
        }
        catch (ArgumentException error)
        {
            return ValidateOptionsResult.Fail(error.Message);
        }
    }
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
