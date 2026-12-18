using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Ramsha.Identity.Contracts;

public class RamshaIdentityUserDto
{
    public string Id { get; set; }
    public virtual string UserName { get; set; }
    public virtual string? Email { get; set; }
    public virtual bool EmailConfirmed { get; set; }
    public virtual string? PhoneNumber { get; set; }
    public virtual bool PhoneNumberConfirmed { get; set; }
    public virtual bool LockoutEnabled { get; set; }
    public virtual DateTimeOffset? LockoutEnd { get; set; }
    public virtual bool IsLockedOut { get; set; }
    public virtual IReadOnlyList<string> Roles { get; set; } = [];
    public virtual int AccessFailedCount { get; set; }
}

/// <summary>All filters apply before counting/paging. Role is a global Identity role name.</summary>
public sealed record IdentityUserQuery(string? Search = null, bool? IsLockedOut = null,
    bool? EmailConfirmed = null, string? Role = null, int PageNumber = 1, int PageSize = 25);
