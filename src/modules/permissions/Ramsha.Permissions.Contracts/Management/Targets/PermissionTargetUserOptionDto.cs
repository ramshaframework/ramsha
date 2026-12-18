namespace Ramsha.Permissions.Contracts;

public sealed record PermissionTargetUserOptionDto(
    Guid Id,
    string UserName,
    string? Email,
    bool IsLockedOut);
