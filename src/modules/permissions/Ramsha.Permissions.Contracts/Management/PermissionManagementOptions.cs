using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Application-configurable management hierarchy and delegation policy.</summary>
public sealed class PermissionManagementOptions
{
    /// <summary>Gets or sets the root permission name for permission management.</summary>
    public string PermissionName { get; set; } = PermissionManagementPermissions.Default;

    /// <summary>Gets the permission name granting scoped permission management.</summary>
    public string ManagePermissionName => $"{PermissionName}:manage";

    /// <summary>Gets the global-only permission name granting cross-scope permission management.</summary>
    public string ManageGlobalPermissionName => $"{PermissionName}:manageGlobal";

    /// <summary>Gets the permission name granting scoped role assignment management.</summary>
    public string ManageRoleAssignmentsPermissionName => $"{PermissionName}:manageRoleAssignments";

    /// <summary>Set by the optional Organization bridge. Empty when Organization is absent.</summary>
    public string? OrganizationRoleAssignmentPermissionName { get; set; }

    /// <summary>Additional application-owned capabilities forbidden to scoped delegates. ManageGlobal is always reserved.</summary>
    public HashSet<string> GlobalOnlyPermissions { get; } = new(StringComparer.Ordinal);
}
