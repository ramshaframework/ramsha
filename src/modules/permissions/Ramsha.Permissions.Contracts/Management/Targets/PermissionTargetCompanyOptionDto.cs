namespace Ramsha.Permissions.Contracts;

public sealed record PermissionTargetCompanyOptionDto(
    Guid Id,
    string Code,
    string DisplayName,
    bool CanManageAllBranches);
