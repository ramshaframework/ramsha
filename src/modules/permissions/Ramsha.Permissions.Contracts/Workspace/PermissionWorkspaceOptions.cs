namespace Ramsha.Permissions.Contracts;
/// <summary>Explicit opt-in. No accounts, secrets, grants or migrations are bootstrapped.</summary>
public sealed class PermissionWorkspaceOptions
{
    /// <summary>Management hierarchy root. Legacy default preserves existing grants; configure before building the application.</summary>
    public string PermissionName { get; set; } = PermissionWorkspacePermissions.Permissions.Default;
    public string ManagePermissionName => $"{PermissionName}:manage";
    public string ManageGlobalPermissionName => $"{PermissionName}:manageGlobal";
    public string ManageRoleAssignmentsPermissionName => $"{PermissionName}:manageRoleAssignments";
    public bool Enabled { get; set; }
    public bool OrganizationScopes { get; set; }
    public HashSet<string> GlobalOnlyPermissions { get; } = new(StringComparer.Ordinal)
    {
        PermissionWorkspacePermissions.Permissions.ManageGlobal,
        PermissionWorkspacePermissions.Users, PermissionWorkspacePermissions.Roles
    };
}
public interface IPermissionRevisionReader
{
    Task<string> GetRevisionAsync(Guid userId, Guid? companyId, CancellationToken cancellationToken = default);
}
