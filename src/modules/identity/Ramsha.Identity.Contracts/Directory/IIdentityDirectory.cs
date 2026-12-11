namespace Ramsha.Identity.Contracts;

/// <summary>Trusted in-process user/role reads shared by modules. Callers authorize scope and visibility before exposing data.</summary>
/// <remarks>No management permission bypass or public enumeration endpoint. Supports configured Identity key/entity replacements.</remarks>
public interface IIdentityDirectory<TId> where TId : IEquatable<TId>
{
    Task<IdentityDirectoryUser<TId>?> FindUserAsync(TId userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IdentityDirectoryUser<TId>>> SearchUsersAsync(string? search, int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IdentityDirectoryUser<TId>>> FindUsersByIdsAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default);
    Task<IdentityDirectoryRole<TId>?> FindRoleByIdAsync(TId roleId, CancellationToken cancellationToken = default);
    Task<IdentityDirectoryRole<TId>?> FindRoleByNameAsync(string exactRoleName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IdentityDirectoryRole<TId>>> SearchRolesAsync(string? search, int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IdentityDirectoryRole<TId>>> FindRolesByIdsAsync(IReadOnlyCollection<TId> roleIds, CancellationToken cancellationToken = default);
    Task<bool> HasRoleAsync(TId userId, TId roleId, CancellationToken cancellationToken = default);
}
