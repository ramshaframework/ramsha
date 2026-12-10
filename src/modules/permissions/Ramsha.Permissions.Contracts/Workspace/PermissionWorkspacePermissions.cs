namespace Ramsha.Permissions.Contracts;
/// <summary>
/// Stable ERP identity and permission-management permission names.
/// </summary>
public static class PermissionWorkspacePermissions
{
    public const string GroupName = "identity";
    public const string Users = $"{GroupName}:users";
    public const string Roles = $"{GroupName}:roles";
    public static class Permissions
    {

        /// <summary>View permission catalog and direct grants within authorized scopes.</summary>
        public const string Default = $"{GroupName}:permissions";
        /// <summary>Grant or revoke scoped direct permissions (UC, UCB) within authorized scopes.</summary>
        public const string Manage = $"{Default}:manage";
        /// <summary>
        /// Grant or revoke global direct user grants (U) and shared role grants (R).
        /// Restricted exclusively to direct user provider (U) to prevent scoped escalation.
        /// </summary>
        public const string ManageGlobal = $"{Default}:manageGlobal";
        /// <summary>Assign, toggle, expire, and remove scoped user role assignments.</summary>
        public const string ManageRoleAssignments = $"{Default}:manageRoleAssignments";
    }
}
