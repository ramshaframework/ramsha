namespace Ramsha.Common.Domain;

/// <summary>Fail-closed default when no user system provides a user finder.</summary>
public sealed class DefaultUserFinder<TId> : IUserFinder<TId> where TId : IEquatable<TId>
{
    public Task<UserInfo<TId>?> FindAsync(TId userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<UserInfo<TId>?>(null);
    }
    public Task<bool> ExistsAsync(TId userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<bool>(false);
    }
    public Task<IReadOnlyList<UserInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<UserInfo<TId>>>([]);
    }
    public Task<IReadOnlyList<UserInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<UserInfo<TId>>>([]);
    }
    public Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<bool>(false);
    }
}
