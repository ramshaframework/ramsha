using Ramsha.Identity.Shared;
using Ramsha.Localization;

namespace Ramsha.Identity.Contracts;

/// <summary>Input DTO for creating a new identity user.</summary>
public class CreateRamshaIdentityUserDto
{
    /// <summary>Gets or sets the username.</summary>
    [LocalizedRequired<RamshaIdentityResource>]
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the initial password.</summary>
    [LocalizedRequired<RamshaIdentityResource>]
    public string Password { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional email address.</summary>
    [LocalizedEmailAddress<RamshaIdentityResource>]
    public string? Email { get; set; }

    /// <summary>Gets or sets the optional phone number.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Gets or sets optional initial global role names to assign.</summary>
    public string[]? Roles { get; set; }
}
