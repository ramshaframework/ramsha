using System.Linq.Expressions;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Repository-backed <see cref="IUserFinder{TId}"/> implementation providing read-only user lookups and paging.
/// </summary>
public sealed class IdentityUserFinder<TUser, TId, TUserRole, TUserClaim, TUserLogin, TUserToken>(
    IIdentityUserRepository<TUser, TId> users,
    IUnitOfWorkManager work) : IUserFinder<TId>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
{
    /// <inheritdoc />
    public async Task<bool> ExistsAsync(TId userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var unit = work.Begin(new());
        return await users.AnyAsync(x => x.Id.Equals(userId), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<UserInfo<TId>?> FindAsync(TId userId, CancellationToken cancellationToken = default)
        => (await ReadUsersAsync(x => x.Id.Equals(userId), 1, cancellationToken)).FirstOrDefault();

    /// <inheritdoc />
    public Task<IReadOnlyList<UserInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default)
        => ReadUsersAsync(
            x => string.IsNullOrWhiteSpace(search) || x.UserName.Contains(search) || x.Email != null && x.Email.Contains(search),
            Math.Clamp(take, 1, 200),
            cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new List<UserInfo<TId>>();
        foreach (var batch in userIds.Distinct().Chunk(200))
        {
            result.AddRange(await ReadUsersAsync(x => batch.Contains(x.Id), 200, cancellationToken));
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<PagedResultDto<UserInfo<TId>>> QueryAsync(
        string? search = null,
        IReadOnlyCollection<TId>? includeUserIds = null,
        IReadOnlyCollection<TId>? excludeUserIds = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var unit = work.Begin(new());
        pageNumber = Math.Clamp(pageNumber, 1, int.MaxValue / 100);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var term = search?.Trim().ToUpperInvariant();
        var included = includeUserIds?.ToArray();
        var excluded = excludeUserIds?.ToArray();
        Expression<Func<TUser, bool>> filter = x =>
            (included == null || included.Contains(x.Id)) && (excluded == null || !excluded.Contains(x.Id)) &&
            (string.IsNullOrEmpty(term) || x.NormalizedUserName != null && x.NormalizedUserName.Contains(term) ||
                x.NormalizedEmail != null && x.NormalizedEmail.Contains(term));
        var count = await users.CountAsync(filter, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var items = await users.ReadOnlyListAsync<UserInfo<TId>>(
            b => b.Where(filter)
                .OrderBy(x => x.NormalizedUserName).ThenBy(x => x.Id)
                .Skip((pageNumber - 1) * pageSize).Take(pageSize)
                .Select(x => new UserInfo<TId>(x.Id, x.UserName, x.Email, x.LockoutEnabled && x.LockoutEnd.HasValue && x.LockoutEnd > now)),
            cancellationToken);
        await unit.CompleteAsync(cancellationToken);
        return new(count, pageNumber, pageSize, items);
    }

    /// <inheritdoc />
    public async Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var unit = work.Begin(new());
        return await users.AnyAsync(x => x.Id.Equals(userId) && x.Roles.Any(r => r.RoleId.Equals(roleId)), cancellationToken);
    }

    private async Task<IReadOnlyList<UserInfo<TId>>> ReadUsersAsync(Expression<Func<TUser, bool>> predicate, int take, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var unit = work.Begin(new());
        var now = DateTimeOffset.UtcNow;
        return await users.ReadOnlyListAsync<UserInfo<TId>>(
            b => b.Where(predicate).OrderBy(x => x.UserName).ThenBy(x => x.Id).Take(take)
                .Select(x => new UserInfo<TId>(x.Id, x.UserName, x.Email, x.LockoutEnabled && x.LockoutEnd > now)),
            ct);
    }
}
