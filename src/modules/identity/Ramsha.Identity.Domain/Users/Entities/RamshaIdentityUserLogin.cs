using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>Entity linking an external authentication provider login to an identity user.</summary>
public class RamshaIdentityUserLogin<TId> : Entity
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUserLogin()
    {
    }

    /// <summary>Initializes a user login entry.</summary>
    public RamshaIdentityUserLogin(TId userId, string loginProvider, string providerKey, string? providerDisplayName = null)
    {
        UserId = userId;
        InitializeFrom(loginProvider, providerKey, providerDisplayName);
    }

    /// <summary>Gets or sets the owning user identifier.</summary>
    public virtual TId UserId { get; set; }

    /// <summary>Gets or sets the external login provider name.</summary>
    public virtual string LoginProvider { get; set; }

    /// <summary>Gets or sets the external provider key for the user.</summary>
    public virtual string ProviderKey { get; set; }

    /// <summary>Gets or sets the optional provider display name.</summary>
    public virtual string? ProviderDisplayName { get; set; }

    /// <summary>Initializes login provider fields.</summary>
    public void InitializeFrom(string loginProvider, string providerKey, string? providerDisplayName = null)
    {
        LoginProvider = loginProvider;
        ProviderKey = providerKey;
        ProviderDisplayName = providerDisplayName;
    }

    /// <inheritdoc />
    public override object GetId()
    {
        return new { LoginProvider, ProviderKey };
    }
}
