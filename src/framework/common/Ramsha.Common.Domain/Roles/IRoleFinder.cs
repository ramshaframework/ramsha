namespace Ramsha.Common.Domain;

/// <summary>
/// Trusted in-process role metadata reads, independent of the Identity module.
/// </summary>
public interface IRoleFinder<TId> where TId : IEquatable<TId>
{
    /// <summary>Finds a role by identifier.</summary>
    Task<RoleInfo<TId>?> FindAsync(TId roleId, CancellationToken cancellationToken = default);

    /// <summary>Finds a role matching <paramref name="exactRoleName"/>.</summary>
    Task<RoleInfo<TId>?> FindByNameAsync(string exactRoleName, CancellationToken cancellationToken = default);

    /// <summary>Searches roles matching optional text, returning up to <paramref name="take"/> items.</summary>
    Task<IReadOnlyList<RoleInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default);

    /// <summary>Loads roles matching the specified identifiers.</summary>
    Task<IReadOnlyList<RoleInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> roleIds, CancellationToken cancellationToken = default);
}
