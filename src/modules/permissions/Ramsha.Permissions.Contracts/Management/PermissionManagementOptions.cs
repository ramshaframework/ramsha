using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Application-configurable management hierarchy and delegation policy.</summary>
public sealed class PermissionManagementOptions
{
    /// <summary>Management feature activation; enabled by Permissions.Application, not by Contracts.</summary>
    public bool Enabled { get; set; }

    public string PermissionName { get; set; } = PermissionManagementPermissions.Default;
    public string ManagePermissionName => $"{PermissionName}:manage";
    public string ManageGlobalPermissionName => $"{PermissionName}:manageGlobal";
    public string ManageRoleAssignmentsPermissionName => $"{PermissionName}:manageRoleAssignments";
    /// <summary>Additional application-owned capabilities forbidden to scoped delegates. ManageGlobal is always reserved.</summary>
    public HashSet<string> GlobalOnlyPermissions { get; } = new(StringComparer.Ordinal);
}
