namespace Ramsha.Common.Domain;

/// <summary>
/// Fail-closed default when no user system provides a user finder.
/// </summary>
public sealed class DefaultUserFinder<TId> : IUserFinder<TId> where TId : IEquatable<TId>
{
    /// <inheritdoc />
    public Task<UserInfo<TId>?> FindAsync(TId userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<UserInfo<TId>?>(null);
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(TId userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(false);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<UserInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<UserInfo<TId>>>([]);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<UserInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<UserInfo<TId>>>([]);
    }

    /// <inheritdoc />
    public Task<PagedResultDto<UserInfo<TId>>> QueryAsync(
        string? search = null,
        IReadOnlyCollection<TId>? includeUserIds = null,
        IReadOnlyCollection<TId>? excludeUserIds = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new PagedResultDto<UserInfo<TId>>(0, Math.Clamp(pageNumber, 1, int.MaxValue / 100), Math.Clamp(pageSize, 1, 100), []));
    }

    /// <inheritdoc />
    public Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(false);
    }
}
