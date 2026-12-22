namespace Ramsha.Permissions.Contracts;

/// <summary>Resolved target metadata, canonical provider key, and caller permissions.</summary>
public sealed record ResolvedPermissionTargetDto(
    string ProviderName,
    string ProviderKey,
    string DisplayName,
    string? SecondaryLabel,
    Guid? UserId,
    Guid? RoleId,
    string? RoleName,
    bool? IsDefaultRole,
    bool? IsSystemRole,
    bool? IsTargetLockedOut,
    bool? HasTargetScopeMembership,
    Guid? CompanyId,
    string? CompanyCode,
    string? CompanyName,
    Guid? BranchId,
    string? BranchCode,
    string? BranchName,
    bool IsAllBranches,
    bool IsGlobalScope,
    bool IsSharedRole,
    bool CanRead,
    bool CanUpdate);
