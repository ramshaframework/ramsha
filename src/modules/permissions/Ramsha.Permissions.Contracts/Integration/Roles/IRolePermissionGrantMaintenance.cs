namespace Ramsha.Permissions.Contracts;
/// <summary>
/// Narrow role-lifecycle port used by Identity to keep exact role-name permission keys in sync.
/// Permission storage remains owned and accessed by the Permissions module.
/// </summary>
public interface IRolePermissionGrantMaintenance
{
    Task<bool> HasRoleNameGrantsAsync(string roleName, CancellationToken cancellationToken = default);
    Task<int> RenameRoleGrantsAsync(
        string oldRoleName,
        string newRoleName,
        CancellationToken cancellationToken = default);

    Task<int> DeleteRoleGrantsAsync(string roleName, CancellationToken cancellationToken = default);
}
