using System.Security.Claims;
using Ramsha.Common.Domain;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Domain;

/// <summary>Default identity role entity keyed by <see cref="Guid"/>.</summary>
public class RamshaIdentityRole : RamshaIdentityRole<Guid>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityRole()
    {
    }

    /// <summary>Initializes a role with the specified identifier and name.</summary>
    public RamshaIdentityRole(Guid id, string roleName) : this()
    {
        Id = id;
        Name = roleName;
    }
}

/// <summary>Identity role entity using default user-role and role-claim types.</summary>
public class RamshaIdentityRole<TId> : RamshaIdentityRole<TId, RamshaIdentityUserRole<TId>, RamshaIdentityRoleClaim<TId>>
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityRole()
    {
    }

    /// <summary>Initializes a role with the specified identifier and name.</summary>
    public RamshaIdentityRole(TId id, string roleName) : this()
    {
        Id = id;
        Name = roleName;
    }
}

/// <summary>Generic identity role aggregate root supporting custom user-role and role-claim entities.</summary>
public class RamshaIdentityRole<TId, TUserRole, TRoleClaim> : RamshaIdentityRoleBase<TId>
    where TId : IEquatable<TId>
    where TUserRole : RamshaIdentityUserRole<TId>
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
{
    /// <summary>Gets the collection of user memberships in this role.</summary>
    public virtual ICollection<TUserRole> Users { get; } = new List<TUserRole>();

    /// <summary>Gets the collection of claims associated with this role.</summary>
    public virtual ICollection<TRoleClaim> Claims { get; } = new List<TRoleClaim>();

    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityRole()
    {
    }

    /// <summary>Initializes a role with the specified name.</summary>
    public RamshaIdentityRole(string roleName) : this()
    {
        Name = roleName;
    }

    /// <summary>Adds a claim to this role.</summary>
    public void AddClaim(Claim claim)
    {
        var newClaim = new TRoleClaim() { RoleId = Id };
        newClaim.InitializeFromClaim(claim);
        Claims.Add(newClaim);
    }

    /// <summary>Removes a matching claim from this role if present.</summary>
    public void RemoveClaim(Claim claim)
    {
        var claimToRemove = FindClaim(claim);
        if (claimToRemove is not null)
        {
            Claims.Remove(claimToRemove);
        }
    }

    /// <summary>Finds a role claim matching the type and value of <paramref name="claim"/>.</summary>
    public TRoleClaim? FindClaim(Claim claim)
    {
        return Claims.FirstOrDefault(x => x.ClaimType == claim.Type && x.ClaimValue == claim.Value);
    }
}

/// <summary>Base aggregate root holding common identity role metadata and system-role protection.</summary>
public abstract class RamshaIdentityRoleBase<TId> : AggregateRoot<TId>
    where TId : IEquatable<TId>
{
    private string _name = string.Empty;

    /// <summary>Gets or sets the role name; renaming a system role throws forbidden.</summary>
    public virtual string Name
    {
        get => _name;
        set
        {
            if (IsSystem && !string.Equals(_name, value, StringComparison.Ordinal))
            {
                throw new RamshaErrorException(RamshaResultStatus.Forbidden).WithLocalizedMessage<RamshaIdentityResource>(IdentityMessageKeys.ASystemRoleCannotBeRenamed);
            }

            _name = value;
        }
    }

    /// <summary>Gets or sets the normalized role name used for lookups.</summary>
    public virtual string? NormalizedName { get; set; }

    /// <summary>Assigned by the new-user application flows. Not retroactive.</summary>
    public virtual bool IsDefault { get; set; }

    /// <summary>System-owned roles cannot be renamed or deleted. Grants remain editable.</summary>
    public virtual bool IsSystem { get; private set; }

    /// <summary>Trusted bootstrap/code only. Not exposed through management DTOs.</summary>
    public void MarkAsSystem() => IsSystem = true;
}
