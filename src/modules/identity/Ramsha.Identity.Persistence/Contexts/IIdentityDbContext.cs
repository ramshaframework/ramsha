using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.Persistence;

/// <summary>EF Core database context contract for default identity entities.</summary>
[ConnectionString(RamshaIdentityDbContextConstants.ConnectionStringName)]
public interface IIdentityDbContext : IIdentityDbContext<RamshaIdentityUser, RamshaIdentityRole, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>, RamshaIdentityUserClaim<Guid>, RamshaIdentityUserLogin<Guid>, RamshaIdentityUserToken<Guid>>
{
}

/// <summary>EF Core database context contract for a custom user entity with <see cref="Guid"/> keys.</summary>
public interface IEFIdentityDbContext<TUser> : IIdentityDbContext<TUser, RamshaIdentityRole<Guid>, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>, RamshaIdentityUserClaim<Guid>, RamshaIdentityUserLogin<Guid>, RamshaIdentityUserToken<Guid>>
    where TUser : RamshaIdentityUser, new()
{
}

/// <summary>EF Core database context contract for custom user and role entities with <see cref="Guid"/> keys.</summary>
public interface IEFIdentityDbContext<TUser, TRole> : IIdentityDbContext<TUser, TRole, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>, RamshaIdentityUserClaim<Guid>, RamshaIdentityUserLogin<Guid>, RamshaIdentityUserToken<Guid>>
    where TUser : RamshaIdentityUser, new()
    where TRole : RamshaIdentityRole, new()
{
}

/// <summary>EF Core database context contract for custom user, role, and key types.</summary>
public interface IEFIdentityDbContext<TUser, TRole, TId> : IIdentityDbContext<TUser, TRole, TId, RamshaIdentityUserRole<TId>, RamshaIdentityRoleClaim<TId>, RamshaIdentityUserClaim<TId>, RamshaIdentityUserLogin<TId>, RamshaIdentityUserToken<TId>>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId>, new()
    where TRole : RamshaIdentityRole<TId>, new()
{
}

/// <summary>Full generic EF Core database context contract exposing all identity entity sets.</summary>
public interface IIdentityDbContext<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>
    : IRamshaEFDbContext
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>, new()
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
    where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>, new()
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
{
    /// <summary>Gets the users set.</summary>
    DbSet<TUser> Users { get; }

    /// <summary>Gets the roles set.</summary>
    DbSet<TRole> Roles { get; }

    /// <summary>Gets the user claims set.</summary>
    DbSet<TUserClaim> UserClaims { get; }

    /// <summary>Gets the user-role memberships set.</summary>
    DbSet<TUserRole> UserRoles { get; }

    /// <summary>Gets the external user logins set.</summary>
    DbSet<TUserLogin> UserLogins { get; }

    /// <summary>Gets the user authentication tokens set.</summary>
    DbSet<TUserToken> UserTokens { get; }

    /// <summary>Gets the role claims set.</summary>
    DbSet<TRoleClaim> RoleClaims { get; }
}
