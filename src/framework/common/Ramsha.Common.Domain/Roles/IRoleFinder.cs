namespace Ramsha.Common.Domain;

/// <summary>Trusted in-process role metadata reads, independent of the Identity module.</summary>
public interface IRoleFinder<TId> where TId : IEquatable<TId>
{
    Task<RoleInfo<TId>?> FindAsync(TId roleId, CancellationToken cancellationToken = default);
    Task<RoleInfo<TId>?> FindByNameAsync(string exactRoleName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RoleInfo<TId>>> SearchAsync(string? search, int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RoleInfo<TId>>> FindByIdsAsync(IReadOnlyCollection<TId> roleIds, CancellationToken cancellationToken = default);
}
