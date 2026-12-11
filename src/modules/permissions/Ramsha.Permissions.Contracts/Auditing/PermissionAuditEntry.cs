namespace Ramsha.Permissions.Contracts;

public sealed record PermissionAuditEntry(
    string Operation,
    string? ProviderName,
    string? ProviderKey,
    Guid? TargetUserId,
    Guid? TargetRoleId,
    string? TargetRoleName,
    Guid? CompanyId,
    Guid? BranchId,
    object? Changes,
    bool Succeeded,
    string? ErrorCode = null,
    string? ErrorMessage = null);
