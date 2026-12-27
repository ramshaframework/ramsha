using System.Security.Claims;
using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>Default identity user entity keyed by <see cref="Guid"/>.</summary>
public class RamshaIdentityUser : RamshaIdentityUser<Guid>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUser()
    {
    }

    /// <summary>Initializes a user with the specified identifier and username.</summary>
    public RamshaIdentityUser(Guid id, string username) : base(id, username)
    {
    }
}

/// <summary>Identity user entity using default claim, role, login, and token entity types.</summary>
public class RamshaIdentityUser<TId>
    : RamshaIdentityUser<TId, RamshaIdentityUserClaim<TId>, RamshaIdentityUserRole<TId>, RamshaIdentityUserLogin<TId>, RamshaIdentityUserToken<TId>>
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUser()
    {
    }

    /// <summary>Initializes a user with the specified identifier and username.</summary>
    public RamshaIdentityUser(TId id, string username) : base(id, username)
    {
    }
}

/// <summary>Generic identity user aggregate root managing roles, claims, logins, and authentication tokens.</summary>
public class RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>
    : RamshaIdentityUserBase<TId>
    where TId : IEquatable<TId>
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUser()
    {
    }

    /// <summary>Initializes a user with the specified identifier and username.</summary>
    public RamshaIdentityUser(TId id, string userName) : this()
    {
        Id = id;
        UserName = userName;
    }

    /// <summary>Gets the collection of role memberships.</summary>
    public virtual ICollection<TUserRole> Roles { get; } = new List<TUserRole>();

    /// <summary>Gets the collection of user claims.</summary>
    public virtual ICollection<TUserClaim> Claims { get; } = new List<TUserClaim>();

    /// <summary>Gets the collection of external logins.</summary>
    public virtual ICollection<TUserLogin> Logins { get; } = new List<TUserLogin>();

    /// <summary>Gets the collection of authentication tokens.</summary>
    public virtual ICollection<TUserToken> Tokens { get; } = new List<TUserToken>();

    /// <summary>Adds a role membership if not already present.</summary>
    public virtual void AddRole(TId roleId)
    {
        if (IsInRole(roleId))
        {
            return;
        }

        Roles.Add(new TUserRole() { UserId = Id, RoleId = roleId });
    }

    /// <summary>Removes a role membership if present.</summary>
    public virtual void RemoveRole(TId roleId)
    {
        if (!IsInRole(roleId))
        {
            return;
        }

        var role = Roles.FirstOrDefault(r => r.RoleId.Equals(roleId));
        if (role is not null)
        {
            Roles.Remove(role);
        }
    }

    /// <summary>Returns whether the user belongs to <paramref name="roleId"/>.</summary>
    public virtual bool IsInRole(TId roleId)
    {
        return Roles.Any(r => r.RoleId.Equals(roleId));
    }

    /// <summary>Finds a user claim matching type and value.</summary>
    public virtual TUserClaim? FindClaim(Claim claim)
    {
        return Claims.FirstOrDefault(c => c.ClaimType == claim.Type && c.ClaimValue == claim.Value);
    }

    /// <summary>Replaces all claims matching <paramref name="claim"/> with <paramref name="newClaim"/>.</summary>
    public virtual void ReplaceClaim(Claim claim, Claim newClaim)
    {
        var userClaims = Claims.Where(uc => uc.ClaimValue == claim.Value && uc.ClaimType == claim.Type);
        foreach (var userClaim in userClaims)
        {
            userClaim.InitializeFromClaim(newClaim);
        }
    }

    /// <summary>Removes each specified claim if present.</summary>
    public virtual void RemoveClaims(IEnumerable<Claim> claims)
    {
        foreach (var claim in claims)
        {
            RemoveClaim(claim);
        }
    }

    /// <summary>Removes the first matching claim if present.</summary>
    public virtual void RemoveClaim(Claim claim)
    {
        var claimToRemove = Claims.FirstOrDefault(c => c.ClaimValue == claim.Value && c.ClaimType == claim.Type);
        if (claimToRemove is not null)
        {
            Claims.Remove(claimToRemove);
        }
    }

    /// <summary>Finds an external login by provider and key.</summary>
    public virtual TUserLogin? FindLogin(string loginProvider, string providerKey)
    {
        return Logins.FirstOrDefault(userLogin =>
            userLogin.LoginProvider == loginProvider && userLogin.ProviderKey == providerKey);
    }

    /// <summary>Checks whether the specified external login exists.</summary>
    public virtual bool HasLogin(string loginProvider, string providerKey)
        => FindLogin(loginProvider, providerKey) is not null;

    /// <summary>Removes an external login if present.</summary>
    public virtual void RemoveLogin(string loginProvider, string providerKey)
    {
        var login = FindLogin(loginProvider, providerKey);

        if (login is not null)
        {
            Logins.Remove(login);
        }
    }

    /// <summary>Finds an authentication token by provider and name.</summary>
    public virtual TUserToken? FindToken(string loginProvider, string name)
    {
        return Tokens.FirstOrDefault(t => t.LoginProvider == loginProvider && t.Name == name);
    }

    /// <summary>Checks whether the user holds the specified claim.</summary>
    public virtual bool HasClaim(Claim claim)
    {
        return FindClaim(claim) is not null;
    }

    /// <summary>Checks whether the user holds the specified authentication token.</summary>
    public virtual bool HasToken(string loginProvider, string name)
    {
        return FindToken(loginProvider, name) is not null;
    }

    /// <summary>Removes an authentication token if present.</summary>
    public virtual void RemoveToken(string loginProvider, string name)
    {
        var token = Tokens.FirstOrDefault(t => t.LoginProvider == loginProvider && t.Name == name);

        if (token is not null)
        {
            Tokens.Remove(token);
        }
    }

    /// <summary>Adds a claim if an identical one is not already present.</summary>
    public virtual void AddClaim(Claim claim)
    {
        if (!HasClaim(claim))
        {
            var newClaim = new TUserClaim() { UserId = Id };
            newClaim.InitializeFromClaim(claim);
            Claims.Add(newClaim);
        }
    }

    /// <summary>Adds each specified claim if not already present.</summary>
    public virtual void AddClaims(IEnumerable<Claim> claims)
    {
        foreach (var claim in claims)
        {
            AddClaim(claim);
        }
    }

    /// <summary>Adds an external login if not already present.</summary>
    public virtual void AddLogin(string loginProvider, string providerKey, string? providerDisplayName = null)
    {
        if (!HasLogin(loginProvider, providerKey))
        {
            var newLogin = new TUserLogin() { UserId = Id };
            newLogin.InitializeFrom(loginProvider, providerKey, providerDisplayName);
            Logins.Add(newLogin);
        }
    }

    /// <summary>Adds an authentication token or updates its value if already present.</summary>
    public virtual void AddToken(string loginProvider, string name, string? value)
    {
        var token = FindToken(loginProvider, name);
        if (token is null)
        {
            token = new TUserToken() { UserId = Id };
            token.InitializeFrom(loginProvider, name, value);
            Tokens.Add(token);
        }
        else
        {
            token.Value = value;
        }
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return UserName;
    }
}

/// <summary>Base aggregate root holding common identity user properties, auditing, and soft-delete fields.</summary>
public abstract class RamshaIdentityUserBase<TId> : AggregateRoot<TId>, IAudit, ISoftDelete
    where TId : IEquatable<TId>
{
    /// <summary>Initializes an empty instance.</summary>
    public RamshaIdentityUserBase()
    {
    }

    /// <summary>Gets or sets the username.</summary>
    public virtual string UserName { get; set; }

    /// <summary>Gets or sets the email address.</summary>
    public virtual string? Email { get; set; }

    /// <summary>Gets or sets whether the email address is confirmed.</summary>
    public virtual bool EmailConfirmed { get; set; }

    /// <summary>Gets or sets the normalized email address.</summary>
    public virtual string? NormalizedEmail { get; set; }

    /// <summary>Gets or sets the normalized username.</summary>
    public virtual string? NormalizedUserName { get; set; }

    /// <summary>Gets or sets the password hash.</summary>
    public virtual string PasswordHash { get; set; }

    /// <summary>Gets or sets the security stamp invalidated on credential changes.</summary>
    public virtual string? SecurityStamp { get; set; }

    /// <summary>Gets or sets the optimistic concurrency stamp.</summary>
    public virtual string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the phone number.</summary>
    public virtual string? PhoneNumber { get; set; }

    /// <summary>Gets or sets whether the phone number is confirmed.</summary>
    public virtual bool PhoneNumberConfirmed { get; set; }

    /// <summary>Gets or sets whether two-factor authentication is enabled.</summary>
    public virtual bool TwoFactorEnabled { get; set; }

    /// <summary>Gets or sets the lockout expiration timestamp.</summary>
    public virtual DateTimeOffset? LockoutEnd { get; set; }

    /// <summary>Gets or sets whether lockout is enabled for the user.</summary>
    public virtual bool LockoutEnabled { get; set; }

    /// <summary>Gets or sets the failed access attempt count.</summary>
    public virtual int AccessFailedCount { get; set; }

    /// <inheritdoc />
    public string? CreatedBy { get; set; }

    /// <inheritdoc />
    public DateTime CreationDate { get; set; }

    /// <inheritdoc />
    public string? UpdatedBy { get; set; }

    /// <inheritdoc />
    public DateTime? LastUpdateDate { get; set; }

    /// <inheritdoc />
    public string? DeletedBy { get; set; }

    /// <inheritdoc />
    public DateTime? DeletionDate { get; set; }
}
