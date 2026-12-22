using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Snapshot of the caller's effective permissions and UI capabilities for a scope.</summary>
public sealed record EffectivePermissionsSnapshotDto(
    string UserId,
    Guid? CompanyId,
    Guid? BranchId,
    string ScopeMode,
    string Revision,
    DateTime GeneratedAtUtc,
    IReadOnlyList<string> EvaluatedPermissions,
    IReadOnlyList<string> GrantedPermissions,
    IReadOnlyList<string> EffectiveRoles,
    bool CanManagePermissions,
    IReadOnlyList<string> ManageableProviders,
    IReadOnlyList<string> DeclaredPermissions)
{
    /// <summary>Gets or initializes the active permission policy snapshot used during evaluation.</summary>
    public PermissionPolicySnapshot? Policy { get; init; }
}
