namespace Ramsha.Permissions.Shared;

/// <summary>Framework-owned management names; applications may configure a different root.</summary>
public static class PermissionManagementPermissions
{
    /// <summary>Permission group name for permission management capabilities.</summary>
    public const string GroupName = "permissionManagement";

    /// <summary>Default permission allowing read access to permission catalogs and assignments.</summary>
    public const string Default = "permissions";

    /// <summary>Default permission allowing scoped permission management.</summary>
    public const string Manage = $"{Default}:manage";

    /// <summary>Default global-only permission allowing cross-scope permission management.</summary>
    public const string ManageGlobal = $"{Default}:manageGlobal";

    /// <summary>Default permission allowing scoped role assignment management.</summary>
    public const string ManageRoleAssignments = $"{Default}:manageRoleAssignments";
}
