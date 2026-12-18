using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

public sealed record PermissionTargetOptionsDto(
    IReadOnlyList<PermissionTargetUserOptionDto> Users,
    IReadOnlyList<PermissionTargetRoleOptionDto> Roles,
    IReadOnlyList<PermissionTargetCompanyOptionDto> Companies,
    IReadOnlyList<string> ManageableProviders,
    bool HasGlobalPermissionManagement)
{
    public PermissionPolicySnapshot? Policy { get; init; }
}
