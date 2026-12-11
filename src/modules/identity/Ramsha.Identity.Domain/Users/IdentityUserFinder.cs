using System.Linq.Expressions;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Identity.Domain;

public sealed class IdentityUserFinder<TUser, TId, TUserRole, TUserClaim, TUserLogin, TUserToken>(
    IIdentityUserRepository<TUser, TId> users, IUnitOfWorkManager work) : IUserFinder<TId>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
{
    public async Task<bool> ExistsAsync(TId userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested(); using var unit = work.Begin(new());
        return await users.AnyAsync(x => x.Id.Equals(userId), cancellationToken);
    }

    public async Task<UserInfo<TId>?> FindAsync(TId userId, CancellationToken cancellationToken = default)
        => (await ReadUsersAsync(x => x.Id.Equals(userId), 1, cancellationToken)).FirstOrDefault();

    public Task<IReadOnlyList<UserInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default)
        => ReadUsersAsync(x => string.IsNullOrWhiteSpace(search) || x.UserName.Contains(search) || x.Email != null && x.Email.Contains(search), Math.Clamp(take, 1, 200), cancellationToken);

    public async Task<IReadOnlyList<UserInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new List<UserInfo<TId>>();
        foreach (var batch in userIds.Distinct().Chunk(200))
            result.AddRange(await ReadUsersAsync(x => batch.Contains(x.Id), 200, cancellationToken));
        return result;
    }

    public async Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested(); using var unit = work.Begin(new());
        return await users.AnyAsync(x => x.Id.Equals(userId) && x.Roles.Any(r => r.RoleId.Equals(roleId)), cancellationToken);
    }

    private async Task<IReadOnlyList<UserInfo<TId>>> ReadUsersAsync(Expression<Func<TUser, bool>> predicate, int take, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); using var unit = work.Begin(new()); var now = DateTimeOffset.UtcNow;
        return await users.ReadOnlyListAsync<UserInfo<TId>>(b => b.Where(predicate).OrderBy(x => x.UserName).ThenBy(x => x.Id).Take(take)
            .Select(x => new UserInfo<TId>(x.Id, x.UserName, x.Email, x.LockoutEnabled && x.LockoutEnd > now)), ct);
    }

}
