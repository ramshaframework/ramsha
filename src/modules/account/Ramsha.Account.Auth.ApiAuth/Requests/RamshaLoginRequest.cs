namespace Ramsha.Account.Auth.ApiAuth;

/// <summary>
/// Credentials payload submitted to the API login endpoint.
/// </summary>
public class RamshaLoginRequest
{
    /// <summary>Gets or sets the account username.</summary>
    public string UserName { get; set; } = default!;

    /// <summary>Gets or sets the account password.</summary>
    public string Password { get; set; } = default!;

    /// <summary>Gets or sets whether to issue a persistent authentication cookie.</summary>
    public bool RememberMe { get; set; }
}
