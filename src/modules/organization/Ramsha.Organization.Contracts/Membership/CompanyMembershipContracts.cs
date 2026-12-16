namespace Ramsha.Organization.Contracts;

/// <summary>Explicit memberships by default. IncludeUsersWithoutMembership is allowed only with RoleId, for retained role assignees.
/// Global organization access does not create a row in this list.
/// RoleId selects exact company assignments when BranchId is null, or exact branch assignments otherwise.</summary>
public sealed record CompanyMemberQuery(int PageNumber = 1, int PageSize = 25,
    Guid? UserId = null, Guid? RoleId = null, Guid? BranchId = null, bool IncludeUsersWithoutMembership = false);

public sealed record CompanyMemberRoleDto(OrganizationRoleAssignmentDto Assignment, string? RoleName);
public sealed record CompanyMemberBranchDto(Guid Id, string Code, string DisplayName, bool IsActive);
public sealed record CompanyMemberDto(Guid CompanyId, Guid UserId, CompanyMemberUserDto? User, bool HasExplicitMembership,
    bool HasGlobalAccess, BranchAccessMode? BranchAccessMode,
    IReadOnlyList<CompanyMemberBranchDto> Branches, IReadOnlyList<CompanyMemberRoleDto> Roles);
public sealed record CompanyMemberPageDto(int TotalCount, int PageNumber, int PageSize,
    IReadOnlyList<CompanyMemberDto> Items);

/// <summary>Company role when BranchId is null. No Identity UserRole is created.</summary>
public sealed record CompanyMemberRoleInput(Guid RoleId, Guid? BranchId = null, DateTimeOffset? ExpiresAtUtc = null);

/// <summary>Additive: unions selected branches and preserves AllBranches and all existing role assignments.
/// Existing matching active role assignments are kept as-is, including their expiry.</summary>
public sealed record AddCompanyMemberInput(Guid UserId, BranchAccessMode BranchAccessMode,
    IReadOnlyList<Guid>? BranchIds = null, IReadOnlyList<CompanyMemberRoleInput>? Roles = null);

/// <summary>Explicit replacement of access only. Role assignments are retained, even if they become ineffective.
/// ExpectedAccessVersion is returned by PreviewAccessChangeAsync; it detects stale access snapshots.</summary>
public sealed record UpdateCompanyMemberAccessInput(BranchAccessMode BranchAccessMode,
    IReadOnlyList<Guid>? BranchIds, string ExpectedAccessVersion);
public sealed record CompanyMemberAccessPreviewDto(string AccessVersion, bool HasGlobalAccess,
    bool ReducesExplicitAccess, IReadOnlyList<Guid> PotentiallyAffectedRoleAssignmentIds);

public interface ICompanyMembershipQueryService
{
    Task<IReadOnlyList<CompanyMemberUserDto>> SearchUsersForBranchAsync(Guid companyId, Guid branchId, string? search = null, int take = 25, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<IReadOnlyList<CompanyMemberBranchDto>> GetBranchesForScopeAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<CompanyMemberDto> GetBranchMemberAsync(Guid companyId, Guid branchId, Guid userId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    /// <summary>Bounded directory search for the add-member picker; requires access-management authority.</summary>
    Task<IReadOnlyList<CompanyMemberUserDto>> SearchUsersAsync(Guid companyId, string? search = null, int take = 25, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CompanyMemberBranchDto>> GetBranchesAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task<CompanyMemberPageDto> GetMembersAsync(Guid companyId, CompanyMemberQuery query, CancellationToken cancellationToken = default);
    /// <summary>Also returns access/retained roles for a known user without explicit membership.</summary>
    Task<CompanyMemberDto> GetMemberAsync(Guid companyId, Guid userId, CancellationToken cancellationToken = default);
}

public interface ICompanyMembershipService
{
    Task AddAsync(Guid companyId, AddCompanyMemberInput input, CancellationToken cancellationToken = default);
    Task<CompanyMemberAccessPreviewDto> PreviewAccessChangeAsync(Guid companyId, Guid userId,
        SetCompanyAccessRequest input, CancellationToken cancellationToken = default);
    Task UpdateAccessAsync(Guid companyId, Guid userId, UpdateCompanyMemberAccessInput input, CancellationToken cancellationToken = default);
    /// <summary>Removes explicit access only. Does not revoke global access, delete the user, or remove roles.</summary>
    Task RemoveAsync(Guid companyId, Guid userId, CancellationToken cancellationToken = default);
}

public interface ICompanyRoleQueryService
{
    Task<IReadOnlyList<CompanyRoleOptionDto>> SearchRolesForBranchAsync(Guid companyId, Guid branchId, string? search = null, int take = 25, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    /// <summary>Shared role definitions, NOT roles owned by this company. Bounded search, not a full catalog.</summary>
    Task<IReadOnlyList<CompanyRoleOptionDto>> SearchRolesAsync(Guid companyId, string? search = null, int take = 25, CancellationToken cancellationToken = default);
    /// <summary>Users holding this exact assignment scope, including retained assignments without membership and inactive/expired assignments.</summary>
    Task<CompanyMemberPageDto> GetMembersAsync(Guid companyId, Guid roleId, Guid? branchId = null,
        int pageNumber = 1, int pageSize = 25, CancellationToken cancellationToken = default);
}
