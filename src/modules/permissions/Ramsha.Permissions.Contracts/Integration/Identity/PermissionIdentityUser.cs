namespace Ramsha.Permissions.Contracts;

/// <summary>Minimal user projection for permission decisions and target display.</summary>
public sealed record PermissionIdentityUser(
    Guid Id,
    string? UserName,
    string? Email,
    bool IsLockedOut);
