namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Configuration options controlling JWT signing key, issuer, audience, and access token lifetime.
/// </summary>
public class RamshaJwTValidationOptions
{
    /// <summary>Gets or sets the symmetric signing secret key.</summary>
    public string SecurityKey { get; set; }

    /// <summary>Gets or sets the expected token issuer.</summary>
    public string Issuer { get; set; }

    /// <summary>Gets or sets the expected token audience.</summary>
    public string Audience { get; set; }

    /// <summary>Gets or sets the lifetime of newly issued access tokens.</summary>
    public TimeSpan AccessTokenExpiration { get; set; }
}
