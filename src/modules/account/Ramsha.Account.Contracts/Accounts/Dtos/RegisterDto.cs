namespace Ramsha.Account.Contracts;

/// <summary>
/// DTO carrying new account registration details.
/// </summary>
public class RamshaRegisterDto
{
    /// <summary>Gets or sets the desired username.</summary>
    public string Username { get; set; }

    /// <summary>Gets or sets the optional email address.</summary>
    public string? Email { get; set; }

    /// <summary>Gets or sets the initial account password.</summary>
    public string Password { get; set; }
}
