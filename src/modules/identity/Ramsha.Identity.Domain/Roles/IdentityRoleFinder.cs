using System.Linq.Expressions;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Repository-backed <see cref="IRoleFinder{TId}"/> implementation performing exact-name and batched lookups.
/// </summary>
public sealed class IdentityRoleFinder<TRole, TId>(IIdentityRoleRepository<TRole, TId> roles, IUnitOfWorkManager work) : IRoleFinder<TId>
    where TId : IEquatable<TId>
    where TRole : RamshaIdentityRoleBase<TId>
{
    /// <inheritdoc />
    public async Task<RoleInfo<TId>?> FindAsync(TId roleId, CancellationToken cancellationToken = default)
        => (await ReadRolesAsync(x => x.Id.Equals(roleId), 1, cancellationToken)).FirstOrDefault();

    /// <inheritdoc />
    public async Task<RoleInfo<TId>?> FindByNameAsync(string exactRoleName, CancellationToken cancellationToken = default)
    {
        var role = (await ReadRolesAsync(x => x.Name == exactRoleName, 1, cancellationToken)).FirstOrDefault();
        return role is not null && string.Equals(role.Name, exactRoleName, StringComparison.Ordinal) ? role : null;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<RoleInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default)
        => ReadRolesAsync(x => string.IsNullOrWhiteSpace(search) || x.Name.Contains(search), Math.Clamp(take, 1, 200), cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<RoleInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> roleIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new List<RoleInfo<TId>>();
        foreach (var batch in roleIds.Distinct().Chunk(200))
        {
            result.AddRange(await ReadRolesAsync(x => batch.Contains(x.Id), 200, cancellationToken));
        }

        return result;
    }

    private async Task<IReadOnlyList<RoleInfo<TId>>> ReadRolesAsync(Expression<Func<TRole, bool>> predicate, int take, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var unit = work.Begin(new());
        return await roles.ReadOnlyListAsync<RoleInfo<TId>>(
            b => b.Where(predicate).OrderBy(x => x.Name).ThenBy(x => x.Id).Take(take)
                .Select(x => new RoleInfo<TId>(x.Id, x.Name, x.IsDefault, x.IsSystem)),
            ct);
    }
}
