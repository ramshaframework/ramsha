using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IIdentityRoleRepository{TRole, TId}"/>.
/// </summary>
public class EFIdentityRoleRepository<TDbContext, TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>
    : EFCoreRepository<TDbContext, TRole, TId>,
      IIdentityRoleRepository<TRole, TId>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>, new()
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
    where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>, new()
    where TDbContext : IIdentityDbContext<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>
{
    /// <inheritdoc />
    public virtual Task UpdateAsync(TRole role, CancellationToken cancellationToken = default)
        => UnitOfWork(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var db = await GetDbContextAsync();
            if (db.Roles.Local.Any(current => ReferenceEquals(current, role)))
            {
                db.ChangeTracker.DetectChanges();
                return;
            }

            var tracked = await db.Roles.Include(x => x.Claims)
                .FirstOrDefaultAsync(x => x.Id.Equals(role.Id), cancellationToken);
            if (tracked is null)
            {
                throw new InvalidOperationException($"Identity role {role.Id} does not exist.");
            }

            if (ReferenceEquals(tracked, role))
            {
                return;
            }

            var isSystem = tracked.IsSystem;
            if (isSystem && !string.Equals(tracked.Name, role.Name, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("A system role cannot be renamed.");
            }

            db.Entry(tracked).CurrentValues.SetValues(role);
            // System ownership is trusted state and cannot be changed by a detached replacement.
            db.Entry(tracked).Property(x => x.IsSystem).CurrentValue = isSystem;

            var remaining = tracked.Claims.ToList();
            foreach (var incoming in role.Claims)
            {
                incoming.RoleId = tracked.Id;
                var current = remaining.FirstOrDefault(claim =>
                    !EqualityComparer<TId>.Default.Equals(claim.Id, default) && claim.Id.Equals(incoming.Id))
                    ?? remaining.FirstOrDefault(claim => claim.ClaimType == incoming.ClaimType && claim.ClaimValue == incoming.ClaimValue);
                if (current is null)
                {
                    tracked.Claims.Add(incoming);
                    db.Add(incoming);
                }
                else
                {
                    remaining.Remove(current);
                    current.ClaimType = incoming.ClaimType;
                    current.ClaimValue = incoming.ClaimValue;
                }
            }

            foreach (var removed in remaining)
            {
                tracked.Claims.Remove(removed);
                db.Remove(removed);
            }
        });
}
