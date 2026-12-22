using Ramsha.Identity.Shared;
using Ramsha.Localization;

namespace Ramsha.Identity.Contracts;

/// <summary>Request payload for changing a user's password.</summary>
public sealed class ChangeIdentityUserPasswordRequest
{
    /// <summary>Gets or sets the current password.</summary>
    [LocalizedRequired<RamshaIdentityResource>]
    public string OldPassword { get; set; } = string.Empty;

    /// <summary>Gets or sets the new password.</summary>
    [LocalizedRequired<RamshaIdentityResource>]
    public string NewPassword { get; set; } = string.Empty;
}

/// <summary>Request payload for administratively setting a user's password.</summary>
public sealed class SetIdentityUserPasswordRequest
{
    /// <summary>Gets or sets the new password.</summary>
    [LocalizedRequired<RamshaIdentityResource>]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Request payload for updating a user's email address.</summary>
public sealed class SetIdentityUserEmailRequest
{
    /// <summary>Gets or sets the new email address.</summary>
    [LocalizedRequired<RamshaIdentityResource>, LocalizedEmailAddress<RamshaIdentityResource>]
    public string Email { get; set; } = string.Empty;
}

/// <summary>Request payload for updating a user's username.</summary>
public sealed class SetIdentityUserNameRequest
{
    /// <summary>Gets or sets the new username.</summary>
    [LocalizedRequired<RamshaIdentityResource>]
    public string UserName { get; set; } = string.Empty;
}

/// <summary>Request payload for setting or clearing a user's lockout end timestamp.</summary>
public sealed class SetIdentityUserLockoutRequest
{
    /// <summary>Gets or sets the lockout expiration timestamp, or <see langword="null"/> to unlock.</summary>
    public DateTimeOffset? End { get; set; }
}
