using Microsoft.Extensions.Options;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Configuration options controlling JWT signing key, issuer, audience, and access token lifetime.
/// </summary>
public class RamshaJwTValidationOptions
{
    /// <summary>Gets or sets the symmetric signing secret key (at least 32 UTF-8 bytes).</summary>
    public string SecurityKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the expected token issuer.</summary>
    public string Issuer { get; set; } = "RAMSHA_IDENTITY";

    /// <summary>Gets or sets the expected token audience.</summary>
    public string Audience { get; set; } = "RAMSHA_IDENTITY";

    /// <summary>Gets or sets the lifetime of newly issued access tokens.</summary>
    public TimeSpan AccessTokenExpiration { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Gets or sets whether HTTPS is required for bearer metadata endpoints.</summary>
    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>Gets or sets whether the bearer token is saved after authentication.</summary>
    public bool SaveToken { get; set; }

    /// <summary>Gets or sets the permitted clock skew when validating token lifetime.</summary>
    public TimeSpan ClockSkew { get; set; } = TimeSpan.Zero;

    /// <summary>Validates options used for both token creation and bearer validation.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(SecurityKey) || System.Text.Encoding.UTF8.GetByteCount(SecurityKey) < 32)
        {
            throw new ArgumentException("JWT signing key must contain at least 32 UTF-8 bytes.", nameof(SecurityKey));
        }

        if (string.IsNullOrWhiteSpace(Issuer))
        {
            throw new ArgumentException("JWT issuer must be configured.", nameof(Issuer));
        }

        if (string.IsNullOrWhiteSpace(Audience))
        {
            throw new ArgumentException("JWT audience must be configured.", nameof(Audience));
        }

        if (AccessTokenExpiration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(AccessTokenExpiration), "JWT access token expiration must be positive.");
        }

        if (ClockSkew < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ClockSkew), "JWT clock skew cannot be negative.");
        }
    }
}

internal sealed class RamshaJwtValidationOptionsValidator : IValidateOptions<RamshaJwTValidationOptions>
{
    public ValidateOptionsResult Validate(string? name, RamshaJwTValidationOptions options)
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
