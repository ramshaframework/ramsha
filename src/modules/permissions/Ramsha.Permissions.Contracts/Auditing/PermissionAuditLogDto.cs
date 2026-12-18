namespace Ramsha.Permissions.Contracts;

public sealed record PermissionAuditLogDto(
    Guid Id,
    DateTime TimestampUtc,
    Guid? ActorUserId,
    string? ActorUserName,
    string Operation,
    string? ProviderName,
    string? ProviderKey,
    Guid? TargetUserId,
    Guid? TargetRoleId,
    string? TargetRoleName,

    Guid? CompanyId,
    Guid? BranchId,
    string? ChangesJson,
    bool Succeeded,
    string? ErrorCode,
    string? ErrorMessage);
