namespace Ramsha.Common.Domain;

/// <summary>Trusted in-process user reads, independent of the Identity module. Callers authorize visibility before exposing data.</summary>
public interface IUserFinder<TId> where TId : IEquatable<TId>
{
    Task<UserInfo<TId>?> FindAsync(TId userId, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(TId userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default);
    /// <summary>Live global role membership, not claims or organization-scoped membership.</summary>
    Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default);
}
