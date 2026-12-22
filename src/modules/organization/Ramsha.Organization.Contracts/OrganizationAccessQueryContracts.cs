namespace Ramsha.Organization.Contracts;

/// <summary>
/// CompanyId filters explicit memberships, not implicit access through GlobalOrganizationAccess.
/// </summary>
public sealed record UserOrganizationAccessQuery(
    string? Search = null,
    bool? HasGlobalAccess = null,
    Guid? CompanyId = null,
    int PageNumber = 1,
    int PageSize = 25);

/// <summary>Summary row representing a user's global access, company count, and active scoped role count.</summary>
public sealed record UserOrganizationAccessSummaryDto(
    Guid UserId,
    string UserName,
    string? Email,
    bool IsLockedOut,
    bool HasGlobalAccess,
    int CompanyCount,
    int ActiveScopedRoleCount,
    string AccessVersion);

/// <summary>Company membership and selected branches held by a user.</summary>
public sealed record UserOrganizationCompanyDto(
    Guid CompanyId,
    string CompanyCode,
    string CompanyDisplayName,
    bool CompanyIsActive,
    BranchAccessMode BranchAccessMode,
    IReadOnlyList<CompanyMemberBranchDto> Branches);

/// <summary>Enriched scoped role assignment row displayed in user access detail views.</summary>
public sealed record UserOrganizationScopedRoleDto(
    Guid Id,
    Guid UserId,
    Guid RoleId,
    string? RoleName,
    Guid CompanyId,
    string? CompanyCode,
    string? CompanyDisplayName,
    Guid? BranchId,
    string? BranchCode,
    string? BranchDisplayName,
    bool IsActive,
    DateTimeOffset? ExpiresAtUtc);

/// <summary>
/// All explicit memberships and all retained assignments, including inactive/expired ones.
/// AccessVersion fingerprints this user's global/explicit access; it is not a per-company mutation token.
/// </summary>
public sealed record UserOrganizationAccessDetailDto(
    Guid UserId,
    string UserName,
    string? Email,
    bool IsLockedOut,
    bool HasGlobalAccess,
    string AccessVersion,
    IReadOnlyList<UserOrganizationCompanyDto> Companies,
    IReadOnlyList<UserOrganizationScopedRoleDto> ScopedRoles);
