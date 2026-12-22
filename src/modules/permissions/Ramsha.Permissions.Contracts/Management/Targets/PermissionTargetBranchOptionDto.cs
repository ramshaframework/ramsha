namespace Ramsha.Permissions.Contracts;

/// <summary>Selectable branch option for permission target resolution.</summary>
public sealed record PermissionTargetBranchOptionDto(
    Guid Id,
    Guid CompanyId,
    string Code,
    string DisplayName);
