using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>Entity representing a named authentication token stored for an identity user.</summary>
public class RamshaIdentityUserToken<TId> : Entity
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUserToken()
    {
    }

    /// <summary>Initializes a user authentication token.</summary>
    public RamshaIdentityUserToken(TId userId, string loginProvider, string name, string? value)
    {
        UserId = userId;
        InitializeFrom(loginProvider, name, value);
    }

    /// <summary>Gets or sets the owning user identifier.</summary>
    public virtual TId UserId { get; set; } = default!;

    /// <summary>Gets or sets the login provider name.</summary>
    public virtual string LoginProvider { get; set; } = default!;

    /// <summary>Gets or sets the token name.</summary>
    public virtual string Name { get; set; } = default!;

    /// <summary>Gets or sets the token value.</summary>
    public virtual string? Value { get; set; }

    /// <summary>Initializes token metadata fields.</summary>
    public void InitializeFrom(string loginProvider, string name, string? value)
    {
        LoginProvider = loginProvider;
        Name = name;
        Value = value;
    }

    /// <inheritdoc />
    public override object GetId()
    {
        return new { UserId, LoginProvider, Name };
    }
}
