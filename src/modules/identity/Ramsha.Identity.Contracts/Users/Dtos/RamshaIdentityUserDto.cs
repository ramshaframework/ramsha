namespace Ramsha.Identity.Contracts;

/// <summary>DTO representing an identity user and their global roles.</summary>
public class RamshaIdentityUserDto
{
    /// <summary>Gets or sets the user identifier as a string.</summary>
    public string Id { get; set; }

    /// <summary>Gets or sets the username.</summary>
    public virtual string UserName { get; set; }

    /// <summary>Gets or sets the email address.</summary>
    public virtual string? Email { get; set; }

    /// <summary>Gets or sets whether the email address is confirmed.</summary>
    public virtual bool EmailConfirmed { get; set; }

    /// <summary>Gets or sets the phone number.</summary>
    public virtual string? PhoneNumber { get; set; }

    /// <summary>Gets or sets whether the phone number is confirmed.</summary>
    public virtual bool PhoneNumberConfirmed { get; set; }

    /// <summary>Gets or sets whether lockout is enabled for the user.</summary>
    public virtual bool LockoutEnabled { get; set; }

    /// <summary>Gets or sets the lockout expiration timestamp, if any.</summary>
    public virtual DateTimeOffset? LockoutEnd { get; set; }

    /// <summary>Gets or sets whether the user is currently locked out.</summary>
    public virtual bool IsLockedOut { get; set; }

    /// <summary>Gets or sets the global roles assigned to the user.</summary>
    public virtual IReadOnlyList<string> Roles { get; set; } = [];

    /// <summary>Gets or sets the failed access attempt count.</summary>
    public virtual int AccessFailedCount { get; set; }
}

/// <summary>All filters apply before counting/paging. Role is a global Identity role name.</summary>
public sealed record IdentityUserQuery(
    string? Search = null,
    bool? IsLockedOut = null,
    bool? EmailConfirmed = null,
    string? Role = null,
    int PageNumber = 1,
    int PageSize = 25);
