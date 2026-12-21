namespace Ramsha.Common.Domain;

/// <summary>
/// Fail-closed default when no user system provides a role finder.
/// </summary>
public sealed class DefaultRoleFinder<TId> : IRoleFinder<TId> where TId : IEquatable<TId>
{
    /// <inheritdoc />
    public Task<RoleInfo<TId>?> FindAsync(TId roleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<RoleInfo<TId>?>(null);
    }

    /// <inheritdoc />
    public Task<RoleInfo<TId>?> FindByNameAsync(string exactRoleName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<RoleInfo<TId>?>(null);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<RoleInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<RoleInfo<TId>>>([]);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<RoleInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> roleIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<RoleInfo<TId>>>([]);
    }
}
