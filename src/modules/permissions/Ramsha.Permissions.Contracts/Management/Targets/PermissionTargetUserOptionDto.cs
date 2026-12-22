namespace Ramsha.Permissions.Contracts;

/// <summary>Selectable user option for permission target resolution.</summary>
public sealed record PermissionTargetUserOptionDto(
    Guid Id,
    string UserName,
    string? Email,
    bool IsLockedOut);
