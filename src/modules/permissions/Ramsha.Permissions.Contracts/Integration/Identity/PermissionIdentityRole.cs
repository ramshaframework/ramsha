namespace Ramsha.Permissions.Contracts;

/// <summary>Minimal role projection for permission decisions and target display.</summary>
public sealed record PermissionIdentityRole(
    Guid Id,
    string? Name,
    bool IsBase);
