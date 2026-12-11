using Ramsha.Identity.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;


public class RamshaIdentityRole : RamshaIdentityRole<Guid>
{
    public RamshaIdentityRole() { }
    public RamshaIdentityRole(Guid id, string roleName) : this()
    {
        Id = id;
        Name = roleName;
    }
}

public class RamshaIdentityRole<TId> : RamshaIdentityRole<TId, RamshaIdentityUserRole<TId>, RamshaIdentityRoleClaim<TId>>
    where TId : IEquatable<TId>
{
    public RamshaIdentityRole() { }
    public RamshaIdentityRole(TId id, string roleName) : this()
    {
        Id = id;
        Name = roleName;
    }
}

public class RamshaIdentityRole<TId, TUserRole, TRoleClaim> : RamshaIdentityRoleBase<TId>
    where TId : IEquatable<TId>
    where TUserRole : RamshaIdentityUserRole<TId>
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
{

    public virtual ICollection<TUserRole> Users { get; } = new List<TUserRole>();
    public virtual ICollection<TRoleClaim> Claims { get; } = new List<TRoleClaim>();



    public RamshaIdentityRole() { }

    public RamshaIdentityRole(string roleName) : this()
    {
        Name = roleName;
    }

    public void AddClaim(Claim claim)
    {
        var newClaim = new TRoleClaim() { RoleId = Id };
        newClaim.InitializeFromClaim(claim);
        Claims.Add(newClaim);
    }

    public void RemoveClaim(Claim claim)
    {
        var claimToRemove = FindClaim(claim);
        if (claimToRemove is not null)
        {
            Claims.Remove(claimToRemove);
        }
    }

    public TRoleClaim? FindClaim(Claim claim)
    {
        return Claims.FirstOrDefault(x => x.ClaimType == claim.Type && x.ClaimValue == claim.Value);
    }
}

public abstract class RamshaIdentityRoleBase<TId> : AggregateRoot<TId>
    where TId : IEquatable<TId>
{
    private string _name = string.Empty;
    public virtual string Name
    {
        get => _name;
        set
        {
            if (IsSystem && !string.Equals(_name, value, StringComparison.Ordinal))
                throw new RamshaErrorException(RamshaResultStatus.Forbidden).WithLocalizedMessage<RamshaIdentityResource>(IdentityMessageKeys.ASystemRoleCannotBeRenamed);
            _name = value;
        }
    }
    public virtual string? NormalizedName { get; set; }
    /// <summary>Assigned by the new-user application flows. Not retroactive.</summary>
    public virtual bool IsDefault { get; set; }
    /// <summary>System-owned roles cannot be renamed or deleted. Grants remain editable.</summary>
    public virtual bool IsSystem { get; private set; }

    /// <summary>Trusted bootstrap/code only. Not exposed through management DTOs.</summary>
    public void MarkAsSystem() => IsSystem = true;
}
