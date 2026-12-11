namespace Ramsha.Permissions.Shared;

/// <summary>Framework-owned management names; applications may configure a different root.</summary>
public static class PermissionManagementPermissions
{
    public const string GroupName = "permissionManagement";
    public const string Default = "permissions";
    public const string Manage = $"{Default}:manage";
    public const string ManageGlobal = $"{Default}:manageGlobal";
    public const string ManageRoleAssignments = $"{Default}:manageRoleAssignments";
}
