using Ramsha.Identity.Shared;
using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;

namespace Ramsha.Identity.Contracts;

public sealed class ChangeIdentityUserPasswordRequest
{
    [LocalizedRequired<RamshaIdentityResource>] public string OldPassword { get; set; } = string.Empty;
    [LocalizedRequired<RamshaIdentityResource>] public string NewPassword { get; set; } = string.Empty;
}

public sealed class SetIdentityUserPasswordRequest
{
    [LocalizedRequired<RamshaIdentityResource>] public string Password { get; set; } = string.Empty;
}

public sealed class SetIdentityUserEmailRequest
{
    [LocalizedRequired<RamshaIdentityResource>, LocalizedEmailAddress<RamshaIdentityResource>] public string Email { get; set; } = string.Empty;
}

public sealed class SetIdentityUserNameRequest
{
    [LocalizedRequired<RamshaIdentityResource>] public string UserName { get; set; } = string.Empty;
}

public sealed class SetIdentityUserLockoutRequest
{
    public DateTimeOffset? End { get; set; }
}
