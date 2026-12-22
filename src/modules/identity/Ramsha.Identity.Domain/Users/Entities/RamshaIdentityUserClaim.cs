using System.Security.Claims;
using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>Entity representing a claim assigned to an identity user.</summary>
public class RamshaIdentityUserClaim<TId> : Entity<TId>
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUserClaim()
    {
    }

    /// <summary>Initializes a user claim for <paramref name="userId"/> from <paramref name="claim"/>.</summary>
    public RamshaIdentityUserClaim(TId userId, Claim claim)
    {
        UserId = userId;
        InitializeFromClaim(claim);
    }

    /// <summary>Gets or sets the owning user identifier.</summary>
    public virtual TId UserId { get; set; }

    /// <summary>Gets or sets the claim type.</summary>
    public virtual string ClaimType { get; set; }

    /// <summary>Gets or sets the claim value.</summary>
    public virtual string ClaimValue { get; set; }

    /// <summary>Converts this entity to a <see cref="Claim"/> instance.</summary>
    public virtual Claim ToClaim() => new Claim(ClaimType, ClaimValue);

    /// <summary>Copies type and value from <paramref name="claim"/>.</summary>
    public virtual void InitializeFromClaim(Claim claim)
    {
        ClaimType = claim.Type;
        ClaimValue = claim.Value;
    }
}
