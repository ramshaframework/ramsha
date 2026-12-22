using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Aggregated selectable target options and caller capabilities for permission management UIs.</summary>
public sealed record PermissionTargetOptionsDto(
    IReadOnlyList<PermissionTargetUserOptionDto> Users,
    IReadOnlyList<PermissionTargetRoleOptionDto> Roles,
    IReadOnlyList<PermissionTargetCompanyOptionDto> Companies,
    IReadOnlyList<string> ManageableProviders,
    bool HasGlobalPermissionManagement)
{
    /// <summary>Gets or initializes the active permission policy snapshot.</summary>
    public PermissionPolicySnapshot? Policy { get; init; }
}
