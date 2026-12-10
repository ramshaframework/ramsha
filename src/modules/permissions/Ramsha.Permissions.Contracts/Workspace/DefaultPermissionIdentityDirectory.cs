namespace Ramsha.Permissions.Contracts;
public sealed class DefaultPermissionIdentityDirectory : IPermissionIdentityDirectory
{
    public Task<PermissionIdentityUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<PermissionIdentityUser?>(null);
    public Task<IReadOnlyList<PermissionIdentityUser>> SearchUsersAsync(string? search, int take, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PermissionIdentityUser>>([]);
    public Task<IReadOnlyList<PermissionIdentityUser>> FindUsersByIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PermissionIdentityUser>>([]);
    public Task<PermissionIdentityRole?> FindRoleByIdAsync(Guid roleId, CancellationToken cancellationToken = default) => Task.FromResult<PermissionIdentityRole?>(null);
    public Task<PermissionIdentityRole?> FindRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) => Task.FromResult<PermissionIdentityRole?>(null);
    public Task<IReadOnlyList<PermissionIdentityRole>> SearchRolesAsync(string? search, int take, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PermissionIdentityRole>>([]);
    public Task<IReadOnlyList<PermissionIdentityRole>> FindRolesByIdsAsync(IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PermissionIdentityRole>>([]);
    public Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
