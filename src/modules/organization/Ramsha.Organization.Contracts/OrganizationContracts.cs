using Ramsha.Common.Domain;
using Ramsha.Localization;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Contracts;

/// <summary>
/// Controls whether a company member can access all branches or only explicitly listed branches.
/// </summary>
public enum BranchAccessMode
{
    /// <summary>Access is limited to explicitly assigned branches.</summary>
    SelectedBranches = 1,

    /// <summary>Access covers all active branches in the company.</summary>
    AllBranches = 2
}

/// <summary>
/// Classification of an organizational branch.
/// </summary>
public enum BranchType
{
    /// <summary>General-purpose branch.</summary>
    Standard = 0,

    /// <summary>Administrative office branch.</summary>
    Administrative = 1,

    /// <summary>Warehouse or inventory branch.</summary>
    Warehouse = 2,

    /// <summary>Sales branch.</summary>
    Sales = 3
}

/// <summary>Summary DTO for a company.</summary>
public record CompanyDto(Guid Id, string Code, string DisplayName, bool IsActive, Guid? GroupId);

/// <summary>Summary DTO for a company group.</summary>
public record CompanyGroupDto(Guid Id, string Code, string DisplayName, bool IsActive);

/// <summary>Summary DTO for a branch.</summary>
public record BranchDto(Guid Id, Guid CompanyId, string Code, string DisplayName, BranchType Type, bool IsMain, bool IsActive);

/// <summary>Input payload for creating a company group.</summary>
public record CreateCompanyGroupInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName);

/// <summary>Input payload for creating a branch.</summary>
public record CreateBranchInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName,
    BranchType Type = BranchType.Standard,
    bool IsMain = false);

/// <summary>Input payload for creating a company with optional initial branches.</summary>
public record CreateCompanyInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName,
    Guid? GroupId = null,
    List<CreateBranchInput>? Branches = null);

/// <summary>Input payload for updating a company.</summary>
public record UpdateCompanyInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName);

/// <summary>Input payload for updating a branch.</summary>
public record UpdateBranchInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName,
    [property: System.Text.Json.Serialization.JsonRequired] BranchType Type);

/// <summary>Input payload for updating a company group.</summary>
public record UpdateCompanyGroupInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName);

/// <summary>Input payload toggling the active flag on a company, branch, or group.</summary>
public record SetOrganizationActiveInput([property: System.Text.Json.Serialization.JsonRequired] bool IsActive);

/// <summary>Detailed DTO for a company including its assigned group and branches.</summary>
public record CompanyDetailDto(Guid Id, string Code, string DisplayName, bool IsActive, CompanyGroupDto? Group, List<BranchDto> Branches);

/// <summary>Request payload configuring a user's branch access mode and selected branch IDs.</summary>
public record SetCompanyAccessRequest(BranchAccessMode BranchAccessMode, IReadOnlyList<Guid>? BranchIds);

/// <summary>
/// Application service contract for managing companies, company groups, and branches.
/// </summary>
public interface IOrganizationService
{
    /// <summary>Lists all companies.</summary>
    Task<IReadOnlyList<CompanyDto>> GetCompaniesAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets details for a single company.</summary>
    Task<CompanyDetailDto> GetCompanyAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Creates a new company.</summary>
    Task<CompanyDto> CreateCompanyAsync(CreateCompanyInput input, CancellationToken cancellationToken = default);

    /// <summary>Creates a new branch under a company.</summary>
    Task<BranchDto> CreateBranchAsync(Guid companyId, CreateBranchInput input, CancellationToken cancellationToken = default);

    /// <summary>Sets the main branch for its branch type within a company.</summary>
    Task SetMainBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default);

    /// <summary>Deletes a non-main branch.</summary>
    Task DeleteBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default);

    /// <summary>Assigns a company to a company group.</summary>
    Task AssignGroupAsync(Guid companyId, Guid groupId, CancellationToken cancellationToken = default);

    /// <summary>Lists all company groups.</summary>
    Task<IReadOnlyList<CompanyGroupDto>> GetGroupsAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates a new company group.</summary>
    Task<CompanyGroupDto> CreateGroupAsync(CreateCompanyGroupInput input, CancellationToken cancellationToken = default);

    /// <summary>Deletes an unused company group.</summary>
    Task DeleteGroupAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Updates a company's code and display name.</summary>
    // Default implementations preserve existing custom service implementations.
    Task<CompanyDto> UpdateCompanyAsync(Guid id, UpdateCompanyInput input, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Activates or deactivates a company.</summary>
    Task<CompanyDto> SetCompanyActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Removes a company's group assignment.</summary>
    Task RemoveGroupAsync(Guid companyId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Lists all branches belonging to a company.</summary>
    Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Gets a single branch by company and branch identifiers.</summary>
    Task<BranchDto> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Updates a branch's code, display name, and type.</summary>
    Task<BranchDto> UpdateBranchAsync(Guid companyId, Guid branchId, UpdateBranchInput input, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Activates or deactivates a branch.</summary>
    Task<BranchDto> SetBranchActiveAsync(Guid companyId, Guid branchId, bool isActive, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Gets a single company group by identifier.</summary>
    Task<CompanyGroupDto> GetGroupAsync(Guid id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Updates a company group's code and display name.</summary>
    Task<CompanyGroupDto> UpdateGroupAsync(Guid id, UpdateCompanyGroupInput input, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Activates or deactivates a company group.</summary>
    Task<CompanyGroupDto> SetGroupActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}

/// <summary>
/// Application service contract for administering global and company-level organization access.
/// </summary>
public interface IOrganizationAccessService
{
    /// <summary>Returns a paged summary of users and their organization access.</summary>
    Task<PagedResultDto<UserOrganizationAccessSummaryDto>> GetUsersAsync(UserOrganizationAccessQuery query, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Returns detailed organization access for a single user.</summary>
    Task<UserOrganizationAccessDetailDto> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>
    /// Adds only the named branches, preserving every other access row and AllBranches.
    /// </summary>
    Task AddBranchAccessAsync(Guid userId, Guid companyId, IReadOnlyList<Guid> branchIds, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Grants global organization access to a user.</summary>
    Task GrantGlobalAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Revokes global organization access from a user.</summary>
    Task RevokeGlobalAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Configures a user's company and branch access mode.</summary>
    Task SetCompanyAccessAsync(Guid userId, Guid companyId, SetCompanyAccessRequest input, CancellationToken cancellationToken = default);

    /// <summary>Revokes a user's explicit company access.</summary>
    Task RevokeCompanyAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Lists active companies accessible to the current user.</summary>
    Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetMyCompaniesAsync(CancellationToken cancellationToken = default);

    /// <summary>Lists active branches accessible to the current user in a company.</summary>
    Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetMyBranchesAsync(Guid companyId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Runs inside service methods, including non-HTTP callers. The default
/// requires global U grants; applications can replace it with delegated policies.
/// </summary>
public interface IOrganizationManagementAuthorizer
{
    /// <summary>Throws 401/403 if the current actor is not authorized for the target scope.</summary>
    Task AuthorizeAsync(string permissionName, Guid? companyId = null, Guid? branchId = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Scope-aware authorizer contract implemented by Organization.Domain so
/// integration modules can depend on Contracts without referencing Domain.
/// </summary>
public interface IOrganizationScopeManagementAuthorizer : IOrganizationManagementAuthorizer;

/// <summary>Integration event raised when a new company is created.</summary>
public sealed record CompanyCreatedIntegrationEvent(Guid CompanyId);

/// <summary>Integration event raised when a new branch is created.</summary>
public sealed record BranchCreatedIntegrationEvent(Guid CompanyId, Guid BranchId);
