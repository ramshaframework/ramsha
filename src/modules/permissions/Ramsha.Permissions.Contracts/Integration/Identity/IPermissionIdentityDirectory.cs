namespace Ramsha.Permissions.Contracts;

/// <summary>Permissions-owned user/role lookup port. Contains no Organization assignment policy.</summary>
public interface IPermissionIdentityDirectory
{
    Task<PermissionIdentityUser?> FindUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityUser>> SearchUsersAsync(
        string? search,
        int take,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityUser>> FindUsersByIdsAsync(

        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
    Task<PermissionIdentityRole?> FindRoleByIdAsync(
        Guid roleId,
        CancellationToken cancellationToken = default);
    Task<PermissionIdentityRole?> FindRoleByNameAsync(
        string roleName,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityRole>> SearchRolesAsync(
        string? search,
        int take,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityRole>> FindRolesByIdsAsync(
        IReadOnlyCollection<Guid> roleIds,
        CancellationToken cancellationToken = default);
}
