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
}
public interface IOrganizationAccessService
{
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

public sealed record CompanyCreatedIntegrationEvent(Guid CompanyId);
public sealed record BranchCreatedIntegrationEvent(Guid CompanyId, Guid BranchId);
