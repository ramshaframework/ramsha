using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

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
    public PermissionPolicySnapshot? Policy { get; init; }
}
