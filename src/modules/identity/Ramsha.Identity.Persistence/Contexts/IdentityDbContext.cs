using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.Persistence;

/// <summary>
/// Generic EF Core database context persisting identity users, roles, claims, logins, and tokens.
/// </summary>
[ConnectionString(RamshaIdentityDbContextConstants.ConnectionStringName)]
public class IdentityDbContext<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>(
    DbContextOptions<IdentityDbContext<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>> options)
    : RamshaEFDbContext<IdentityDbContext<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>>(options),
      IIdentityDbContext<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>, new()
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
    where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>, new()
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
{
    /// <inheritdoc />
    public DbSet<TUser> Users { get; set; }

    /// <inheritdoc />
    public DbSet<TRole> Roles { get; set; }

    /// <inheritdoc />
    public DbSet<TUserClaim> UserClaims { get; set; }

    /// <inheritdoc />
    public DbSet<TUserRole> UserRoles { get; set; }

    /// <inheritdoc />
    public DbSet<TUserLogin> UserLogins { get; set; }

    /// <inheritdoc />
    public DbSet<TUserToken> UserTokens { get; set; }

    /// <inheritdoc />
    public DbSet<TRoleClaim> RoleClaims { get; set; }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ConfigureIdentity<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>();
    }
}
