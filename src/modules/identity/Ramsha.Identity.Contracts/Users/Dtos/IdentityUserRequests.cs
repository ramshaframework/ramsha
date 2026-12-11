using System.ComponentModel.DataAnnotations;

namespace Ramsha.Identity.Contracts;

public sealed class ChangeIdentityUserPasswordRequest
{
    [Required] public string OldPassword { get; set; } = string.Empty;
    [Required] public string NewPassword { get; set; } = string.Empty;
}

public sealed class SetIdentityUserPasswordRequest
{
    [Required] public string Password { get; set; } = string.Empty;
}

public sealed class SetIdentityUserEmailRequest
{
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
}

public sealed class SetIdentityUserNameRequest
{
    [Required] public string UserName { get; set; } = string.Empty;
}

public sealed class SetIdentityUserLockoutRequest
{
    public DateTimeOffset? End { get; set; }
}
