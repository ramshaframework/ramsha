namespace Ramsha.Permissions.Contracts;

/// <summary>Selectable company option for permission target resolution.</summary>
public sealed record PermissionTargetCompanyOptionDto(
    Guid Id,
    string Code,
    string DisplayName,
    bool CanManageAllBranches);
