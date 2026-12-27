using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IIdentityUserRepository{TUser, TId}"/>.
/// </summary>
public class EFIdentityUserRepository<TDbContext, TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>()
    : EFCoreRepository<IIdentityDbContext<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>, TUser, TId>,
      IIdentityUserRepository<TUser, TId>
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
    public virtual Task UpdateAsync(TUser user, CancellationToken cancellationToken = default)
        => UnitOfWork(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var db = await DbContextProvider.GetDbContextAsync();
            if (db.Users.Local.Any(current => ReferenceEquals(current, user)))
            {
                return;
            }

            var tracked = await db.Users
                .Include(x => x.Claims)
                .Include(x => x.Roles)
                .Include(x => x.Logins)
                .Include(x => x.Tokens)
                .FirstOrDefaultAsync(x => x.Id.Equals(user.Id), cancellationToken);
            if (tracked is null)
            {
                throw new InvalidOperationException($"Identity user {user.Id} does not exist.");
            }

            if (ReferenceEquals(tracked, user))
            {
                return;
            }

            db.Entry(tracked).CurrentValues.SetValues(user);
            foreach (var claim in user.Claims) claim.UserId = tracked.Id;
            foreach (var role in user.Roles) role.UserId = tracked.Id;
            foreach (var login in user.Logins) login.UserId = tracked.Id;
            foreach (var token in user.Tokens) token.UserId = tracked.Id;

            Sync(db, tracked.Claims, user.Claims,
                (current, incoming) => (!EqualityComparer<TId>.Default.Equals(current.Id, default) && current.Id.Equals(incoming.Id)) ||
                    current.ClaimType == incoming.ClaimType && current.ClaimValue == incoming.ClaimValue,
                (current, incoming) =>
                {
                    current.ClaimType = incoming.ClaimType;
                    current.ClaimValue = incoming.ClaimValue;
                });
            Sync(db, tracked.Roles, user.Roles, (current, incoming) => current.RoleId.Equals(incoming.RoleId), (_, _) => { });
            Sync(db, tracked.Logins, user.Logins,
                (current, incoming) => current.LoginProvider == incoming.LoginProvider && current.ProviderKey == incoming.ProviderKey,
                (current, incoming) => current.ProviderDisplayName = incoming.ProviderDisplayName);
            Sync(db, tracked.Tokens, user.Tokens,
                (current, incoming) => current.LoginProvider == incoming.LoginProvider && current.Name == incoming.Name,
                (current, incoming) => current.Value = incoming.Value);
        });

    private static void Sync<T>(IEFDbContext db, ICollection<T> tracked, ICollection<T> incoming, Func<T, T, bool> matches, Action<T, T> update)
        where T : class
    {
        foreach (var current in tracked.ToArray())
        {
            var replacement = incoming.FirstOrDefault(item => matches(current, item));
            if (replacement is null)
            {
                tracked.Remove(current);
                db.Remove(current);
            }
            else if (!ReferenceEquals(current, replacement))
            {
                update(current, replacement);
            }
        }

        foreach (var item in incoming)
        {
            if (!tracked.Any(current => matches(current, item)))
            {
                tracked.Add(item);
                db.Add(item);
            }
        }
    }

    /// <inheritdoc />
    public virtual Task<IdentityRoleMembershipSnapshot> GetRoleMembershipAsync(
        TId userId,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken = default)
        => UnitOfWork(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var db = await DbContextProvider.GetDbContextAsync();
            // One left-joined query also distinguishes a missing user from an existing
            // user with no roles. Liveness is evaluated after reading to support SQLite
            // DateTimeOffset without altering the schema or weakening its semantics.
            var rows = await (from user in db.Users.AsNoTracking()
                // Authorization must never revive a soft-deleted account, even in a
                // trusted scope that has temporarily disabled general data filters.
                where user.Id.Equals(userId) && user.DeletionDate == null
                join membership in db.UserRoles.AsNoTracking() on user.Id equals membership.UserId into memberships
                from membership in memberships.DefaultIfEmpty()
                join role in db.Roles.AsNoTracking() on membership.RoleId equals role.Id into roles
                from role in roles.DefaultIfEmpty()
                select new { user.LockoutEnabled, user.LockoutEnd, RoleName = role == null ? null : role.Name })
                .ToArrayAsync(cancellationToken);
            if (rows.Length == 0)
            {
                return new IdentityRoleMembershipSnapshot(false, false, []);
            }

            var userState = rows[0];
            var locked = userState.LockoutEnabled && userState.LockoutEnd.HasValue && userState.LockoutEnd.Value > utcNow;
            return new IdentityRoleMembershipSnapshot(
                true,
                locked,
                Array.AsReadOnly(locked
                    ? []
                    : rows
                        .Where(x => !string.IsNullOrWhiteSpace(x.RoleName))
                        .Select(x => x.RoleName!)
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(x => x, StringComparer.Ordinal)
                        .ToArray()));
        });

    /// <inheritdoc />
    public virtual Task<PagedResultDto<TUser>> QueryDirectoryAsync(IdentityUserQuery query, CancellationToken cancellationToken = default)
        => UnitOfWork(async () =>
        {
            var db = await DbContextProvider.GetDbContextAsync();
            var now = DateTimeOffset.UtcNow;
            var term = query.Search?.Trim().ToUpperInvariant();
            var role = query.Role?.Trim().ToUpperInvariant();
            var users = db.Users.AsNoTracking();
            if (!string.IsNullOrEmpty(term))
            {
                users = users.Where(x => x.NormalizedUserName != null && x.NormalizedUserName.Contains(term) ||
                    x.NormalizedEmail != null && x.NormalizedEmail.Contains(term) ||
                    x.PhoneNumber != null && x.PhoneNumber.ToUpper().Contains(term));
            }

            if (query.EmailConfirmed.HasValue)
            {
                users = users.Where(x => x.EmailConfirmed == query.EmailConfirmed.Value);
            }

            if (!string.IsNullOrEmpty(role))
            {
                users = users.Where(x => (from membership in db.UserRoles
                    join definition in db.Roles on membership.RoleId equals definition.Id
                    where membership.UserId.Equals(x.Id) && definition.NormalizedName == role
                    select membership.UserId).Any());
            }

            if (query.IsLockedOut.HasValue)
            {
                if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
                {
                    // SQLite cannot order/compare native DateTimeOffset columns. Preserve the
                    // existing schema and compare only the filtered candidate lockout metadata,
                    // then apply matching IDs before the database count and page (no user N+1).
                    var candidates = await users.Select(x => new { x.Id, x.LockoutEnabled, x.LockoutEnd }).ToArrayAsync(cancellationToken);
                    var ids = candidates.Where(x => (x.LockoutEnabled && x.LockoutEnd.HasValue && x.LockoutEnd.Value > now) == query.IsLockedOut.Value)
                        .Select(x => x.Id).ToArray();
                    users = users.Where(x => ids.Contains(x.Id));
                }
                else
                {
                    users = users.Where(x => (x.LockoutEnabled && x.LockoutEnd.HasValue && x.LockoutEnd > now) == query.IsLockedOut.Value);
                }
            }

            var page = Math.Clamp(query.PageNumber, 1, int.MaxValue / 100);
            var size = Math.Clamp(query.PageSize, 1, 100);
            var count = await users.CountAsync(cancellationToken);
            var items = await users.OrderBy(x => x.NormalizedUserName).ThenBy(x => x.Id)
                .Skip((page - 1) * size).Take(size).ToArrayAsync(cancellationToken);
            return new PagedResultDto<TUser>(count, page, size, items);
        });

    /// <inheritdoc />
    public virtual Task<IReadOnlyList<IdentityUserRoleName<TId>>> GetRoleNamesAsync(
        IReadOnlyCollection<TId> userIds,
        CancellationToken cancellationToken = default)
        => UnitOfWork<IReadOnlyList<IdentityUserRoleName<TId>>>(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (userIds.Count == 0)
            {
                return [];
            }

            var ids = userIds.Distinct().ToArray();
            var db = await DbContextProvider.GetDbContextAsync();
            return await (from membership in db.UserRoles.AsNoTracking()
                join role in db.Roles.AsNoTracking() on membership.RoleId equals role.Id
                where ids.Contains(membership.UserId) && role.Name != null
                select new IdentityUserRoleName<TId>(membership.UserId, role.Name!)).ToArrayAsync(cancellationToken);
        });
}
