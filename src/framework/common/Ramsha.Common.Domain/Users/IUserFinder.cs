namespace Ramsha.Common.Domain;

/// <summary>
/// Trusted in-process user reads, independent of the Identity module. Callers authorize visibility before exposing data.
/// </summary>
public interface IUserFinder<TId> where TId : IEquatable<TId>
{
    /// <summary>Finds a user by identifier.</summary>
    Task<UserInfo<TId>?> FindAsync(TId userId, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> if the user exists.</summary>
    Task<bool> ExistsAsync(TId userId, CancellationToken cancellationToken = default);

    /// <summary>Searches users matching optional text, returning up to <paramref name="take"/> items.</summary>
    Task<IReadOnlyList<UserInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default);

    /// <summary>Loads users matching the specified identifiers.</summary>
    Task<IReadOnlyList<UserInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Filtered, stable database page for trusted administrative directories.
    /// A null include set means all users; an empty include set means no users.
    /// Providers must filter before counting/paging. Default preserves existing custom implementations.
    /// </summary>
    Task<PagedResultDto<UserInfo<TId>>> QueryAsync(
        string? search = null,
        IReadOnlyCollection<TId>? includeUserIds = null,
        IReadOnlyCollection<TId>? excludeUserIds = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This user finder does not support directory paging.");

    /// <summary>
    /// Live global role membership, not claims or organization-scoped membership.
    /// </summary>
    Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default);
}
