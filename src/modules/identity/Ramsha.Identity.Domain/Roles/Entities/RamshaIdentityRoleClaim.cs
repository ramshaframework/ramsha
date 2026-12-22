using System.Security.Claims;
using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>Entity representing a claim assigned to an identity role.</summary>
public class RamshaIdentityRoleClaim<TId> : Entity<TId>
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityRoleClaim()
    {
    }

    /// <summary>Initializes a role claim for <paramref name="roleId"/> from <paramref name="claim"/>.</summary>
    public RamshaIdentityRoleClaim(TId roleId, Claim claim)
    {
        RoleId = roleId;
        InitializeFromClaim(claim);
    }

    /// <summary>Gets or sets the owning role identifier.</summary>
    public virtual TId RoleId { get; set; }

    /// <summary>Gets or sets the claim type.</summary>
    public virtual string ClaimType { get; set; }

    /// <summary>Gets or sets the claim value.</summary>
    public virtual string ClaimValue { get; set; }

    /// <summary>Converts this entity to a <see cref="Claim"/> instance.</summary>
    public virtual Claim ToClaim()
    {
        return new Claim(ClaimType, ClaimValue);
    }

    /// <summary>Copies type and value from <paramref name="other"/>.</summary>
    public virtual void InitializeFromClaim(Claim other)
    {
        ClaimType = other?.Type;
        ClaimValue = other?.Value;
    }
}
