namespace Ramsha.Permissions.Contracts;

public sealed record PermissionTargetBranchOptionDto(
    Guid Id,
    Guid CompanyId,
    string Code,
    string DisplayName);
