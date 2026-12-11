using System.Linq.Expressions;
using Ramsha.Common.Domain;
using Ramsha.Identity.Contracts;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Identity.Domain;

public sealed class IdentityDirectory<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>(
    IIdentityUserRepository<TUser, TId> users, IIdentityRoleRepository<TRole, TId> roles, IUnitOfWorkManager work) : IIdentityDirectory<TId>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>, new()
    where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
{
    public async Task<IdentityDirectoryUser<TId>?> FindUserAsync(TId userId, CancellationToken cancellationToken = default)
        => (await ReadUsersAsync(x => x.Id.Equals(userId), 1, cancellationToken)).FirstOrDefault();

    public Task<IReadOnlyList<IdentityDirectoryUser<TId>>> SearchUsersAsync(string? search, int take, CancellationToken cancellationToken = default)
        => ReadUsersAsync(x => string.IsNullOrWhiteSpace(search) || x.UserName.Contains(search) || x.Email != null && x.Email.Contains(search), Math.Clamp(take, 1, 200), cancellationToken);

    public async Task<IReadOnlyList<IdentityDirectoryUser<TId>>> FindUsersByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new List<IdentityDirectoryUser<TId>>();
        foreach (var batch in userIds.Distinct().Chunk(200))
            result.AddRange(await ReadUsersAsync(x => batch.Contains(x.Id), 200, cancellationToken));
        return result;
    }

    public async Task<IdentityDirectoryRole<TId>?> FindRoleByIdAsync(TId roleId, CancellationToken cancellationToken = default)
        => (await ReadRolesAsync(x => x.Id.Equals(roleId), 1, cancellationToken)).FirstOrDefault();

    public async Task<IdentityDirectoryRole<TId>?> FindRoleByNameAsync(string exactRoleName, CancellationToken cancellationToken = default)
    {
        var role = (await ReadRolesAsync(x => x.Name == exactRoleName, 1, cancellationToken)).FirstOrDefault();
        return role is not null && string.Equals(role.Name, exactRoleName, StringComparison.Ordinal) ? role : null;
    }

    public Task<IReadOnlyList<IdentityDirectoryRole<TId>>> SearchRolesAsync(string? search, int take, CancellationToken cancellationToken = default)
        => ReadRolesAsync(x => string.IsNullOrWhiteSpace(search) || x.Name.Contains(search), Math.Clamp(take, 1, 200), cancellationToken);

    public async Task<IReadOnlyList<IdentityDirectoryRole<TId>>> FindRolesByIdsAsync(IReadOnlyCollection<TId> roleIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new List<IdentityDirectoryRole<TId>>();
        foreach (var batch in roleIds.Distinct().Chunk(200))
            result.AddRange(await ReadRolesAsync(x => batch.Contains(x.Id), 200, cancellationToken));
        return result;
    }

    public async Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested(); using var unit = work.Begin(new());
        return await users.AnyAsync(x => x.Id.Equals(userId) && x.Roles.Any(r => r.RoleId.Equals(roleId)), cancellationToken);
    }

    private async Task<IReadOnlyList<IdentityDirectoryUser<TId>>> ReadUsersAsync(Expression<Func<TUser, bool>> predicate, int take, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); using var unit = work.Begin(new()); var now = DateTimeOffset.UtcNow;
        return await users.ReadOnlyListAsync<IdentityDirectoryUser<TId>>(b => b.Where(predicate).OrderBy(x => x.UserName).ThenBy(x => x.Id).Take(take)
            .Select(x => new IdentityDirectoryUser<TId>(x.Id, x.UserName, x.Email, x.LockoutEnabled && x.LockoutEnd > now)), ct);
    }

    private async Task<IReadOnlyList<IdentityDirectoryRole<TId>>> ReadRolesAsync(Expression<Func<TRole, bool>> predicate, int take, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); using var unit = work.Begin(new());
        return await roles.ReadOnlyListAsync<IdentityDirectoryRole<TId>>(b => b.Where(predicate).OrderBy(x => x.Name).ThenBy(x => x.Id).Take(take)
            .Select(x => new IdentityDirectoryRole<TId>(x.Id, x.Name, x.IsBase)), ct);
    }
}
