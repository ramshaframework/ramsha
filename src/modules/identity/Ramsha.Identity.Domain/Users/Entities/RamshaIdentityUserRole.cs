using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>Join entity linking an identity user to a global identity role.</summary>
public class RamshaIdentityUserRole<TId> : Entity
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUserRole()
    {
    }

    /// <summary>Initializes a user-role link.</summary>
    public RamshaIdentityUserRole(TId userId, TId roleId)
    {
        UserId = userId;
        RoleId = roleId;
    }

    /// <summary>Gets or sets the user identifier.</summary>
    public virtual TId UserId { get; set; }

    /// <summary>Gets or sets the role identifier.</summary>
    public virtual TId RoleId { get; set; }

    /// <inheritdoc />
    public override object GetId()
    {
        return new { UserId, RoleId };
    }
}
