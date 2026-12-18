namespace Ramsha.Permissions.Contracts;

public sealed record PermissionTargetRoleOptionDto(
    Guid Id,
    string Name,
    bool IsDefault,
    bool IsSystem);
