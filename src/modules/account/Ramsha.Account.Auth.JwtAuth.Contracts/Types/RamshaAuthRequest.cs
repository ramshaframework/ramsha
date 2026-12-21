namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Credentials payload submitted to the JWT authentication endpoint.
/// </summary>
public class RamshaJwtAuthenticateRequest
{
    /// <summary>Gets or sets the username.</summary>
    public string UserName { get; set; }

    /// <summary>Gets or sets the password.</summary>
    public string Password { get; set; }
}
