namespace Ramsha.Permissions.Contracts;

/// <summary>Selectable role option for permission target resolution.</summary>
public sealed record PermissionTargetRoleOptionDto(
    Guid Id,
    string Name,
    bool IsDefault,
    bool IsSystem);
