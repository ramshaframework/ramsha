namespace Ramsha.Account.Auth.ApiAuth;

/// <summary>
/// Response returned after successful API cookie login.
/// </summary>
public class RamshaLoginResponse
{
    /// <summary>Gets or sets the authenticated username.</summary>
    public string Username { get; set; }
}
