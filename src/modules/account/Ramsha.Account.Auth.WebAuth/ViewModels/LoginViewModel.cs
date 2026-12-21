using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;

namespace Ramsha.Account.Auth.WebAuth;

/// <summary>
/// View model binding interactive web login form inputs and external schemes.
/// </summary>
public class RamshaLoginViewModel
{
    /// <summary>Gets or sets the username.</summary>
    [Required]
    public string UserName { get; set; } = default!;

    /// <summary>Gets or sets the password.</summary>
    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = default!;

    /// <summary>Gets or sets whether to persist the sign-in cookie across sessions.</summary>
    [Display(Name = "Remember me?")]
    public bool RememberMe { get; set; }

    /// <summary>Gets or sets available external authentication schemes.</summary>
    public IList<AuthenticationScheme>? ExternalLogins { get; set; }

    /// <summary>Gets or sets the local return URL after login.</summary>
    public string? ReturnUrl { get; set; }

    /// <summary>Gets or sets an optional authentication error message.</summary>
    public string? ErrorMessage { get; set; }
}
