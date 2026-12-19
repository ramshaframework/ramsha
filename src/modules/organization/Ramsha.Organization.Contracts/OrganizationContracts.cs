using Ramsha.Organization.Shared;
using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;
using Ramsha.Common.Domain;

namespace Ramsha.Organization.Contracts;

public enum BranchAccessMode { SelectedBranches = 1, AllBranches = 2 }
public enum BranchType { Standard = 0, Administrative = 1, Warehouse = 2, Sales = 3 }
public record CompanyDto(Guid Id, string Code, string DisplayName, bool IsActive, Guid? GroupId);
public record CompanyGroupDto(Guid Id, string Code, string DisplayName, bool IsActive);
public record BranchDto(Guid Id, Guid CompanyId, string Code, string DisplayName, BranchType Type, bool IsMain, bool IsActive);
public record CreateCompanyGroupInput([LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code, [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName);
public record CreateBranchInput([LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code, [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName, BranchType Type = BranchType.Standard, bool IsMain = false);
public record CreateCompanyInput([LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code, [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName, Guid? GroupId = null, List<CreateBranchInput>? Branches = null);
public record UpdateCompanyInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName);
public record UpdateBranchInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName,
    [property: System.Text.Json.Serialization.JsonRequired] BranchType Type);
public record UpdateCompanyGroupInput(
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(50)] string Code,
    [LocalizedRequired<RamshaOrganizationResource>, LocalizedMaxLength<RamshaOrganizationResource>(250)] string DisplayName);
public record SetOrganizationActiveInput([property: System.Text.Json.Serialization.JsonRequired] bool IsActive);
public record CompanyDetailDto(Guid Id, string Code, string DisplayName, bool IsActive, CompanyGroupDto? Group, List<BranchDto> Branches);
public record SetCompanyAccessRequest(BranchAccessMode BranchAccessMode, IReadOnlyList<Guid>? BranchIds);

public interface IOrganizationService
{
    Task<IReadOnlyList<CompanyDto>> GetCompaniesAsync(CancellationToken cancellationToken = default);
    Task<CompanyDetailDto> GetCompanyAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CompanyDto> CreateCompanyAsync(CreateCompanyInput input, CancellationToken cancellationToken = default);
    Task<BranchDto> CreateBranchAsync(Guid companyId, CreateBranchInput input, CancellationToken cancellationToken = default);
    Task SetMainBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
    Task DeleteBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
    Task AssignGroupAsync(Guid companyId, Guid groupId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CompanyGroupDto>> GetGroupsAsync(CancellationToken cancellationToken = default);
    Task<CompanyGroupDto> CreateGroupAsync(CreateCompanyGroupInput input, CancellationToken cancellationToken = default);
    Task DeleteGroupAsync(Guid id, CancellationToken cancellationToken = default);

    // Default implementations preserve existing custom service implementations.
    Task<CompanyDto> UpdateCompanyAsync(Guid id, UpdateCompanyInput input, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<CompanyDto> SetCompanyActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task RemoveGroupAsync(Guid companyId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<BranchDto> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<BranchDto> UpdateBranchAsync(Guid companyId, Guid branchId, UpdateBranchInput input, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<BranchDto> SetBranchActiveAsync(Guid companyId, Guid branchId, bool isActive, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<CompanyGroupDto> GetGroupAsync(Guid id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<CompanyGroupDto> UpdateGroupAsync(Guid id, UpdateCompanyGroupInput input, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<CompanyGroupDto> SetGroupActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}
public interface IOrganizationAccessService
{
    Task<PagedResultDto<UserOrganizationAccessSummaryDto>> GetUsersAsync(UserOrganizationAccessQuery query, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<UserOrganizationAccessDetailDto> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    /// <summary>Adds only the named branches, preserving every other access row and AllBranches.</summary>
    Task AddBranchAccessAsync(Guid userId, Guid companyId, IReadOnlyList<Guid> branchIds, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task GrantGlobalAsync(Guid userId, CancellationToken cancellationToken = default);
    Task RevokeGlobalAsync(Guid userId, CancellationToken cancellationToken = default);
    Task SetCompanyAccessAsync(Guid userId, Guid companyId, SetCompanyAccessRequest input, CancellationToken cancellationToken = default);
    Task RevokeCompanyAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetMyCompaniesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetMyBranchesAsync(Guid companyId, CancellationToken cancellationToken = default);
}

/// <summary>Runs inside service methods, including non-HTTP callers. The default
/// requires global U grants; applications can replace it with delegated policies.</summary>
public interface IOrganizationManagementAuthorizer
{
    Task AuthorizeAsync(string permissionName, Guid? companyId = null, Guid? branchId = null, CancellationToken cancellationToken = default);
}

/// <summary>Scope-aware authorizer contract implemented by Organization.Domain so
/// integration modules can depend on Contracts without referencing Domain.</summary>
public interface IOrganizationScopeManagementAuthorizer : IOrganizationManagementAuthorizer;

public sealed record CompanyCreatedIntegrationEvent(Guid CompanyId);
public sealed record BranchCreatedIntegrationEvent(Guid CompanyId, Guid BranchId);
