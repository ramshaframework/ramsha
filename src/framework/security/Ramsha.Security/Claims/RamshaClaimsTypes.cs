using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Centralized, configurable claim type URIs used throughout Ramsha security and authorization.
/// </summary>
public static class RamshaClaimsTypes
{
    /// <summary>Gets or sets the claim type representing the username.</summary>
    public static string Username { get; set; } = ClaimTypes.Name;

    /// <summary>Gets or sets the claim type representing the user's given name.</summary>
    public static string Name { get; set; } = ClaimTypes.GivenName;

    /// <summary>Gets or sets the claim type representing the user's surname.</summary>
    public static string SurName { get; set; } = ClaimTypes.Surname;

    /// <summary>Gets or sets the claim type representing the unique user identifier.</summary>
    public static string UserId { get; set; } = ClaimTypes.NameIdentifier;

    /// <summary>Gets or sets the claim type representing a role assignment.</summary>
    public static string Role { get; set; } = ClaimTypes.Role;

    /// <summary>Gets or sets the claim type representing the user's email address.</summary>
    public static string Email { get; set; } = ClaimTypes.Email;
}
