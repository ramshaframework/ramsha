using Ramsha.Organization.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Api;

[Authorize]
[Route("/api/organization/companies")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CompaniesController(IOrganizationService service) : RamshaApiController
{
    [Authorize(Policy = OrganizationPermissions.Companies.Default)]
    [HttpGet] public Task<IReadOnlyList<CompanyDto>> Get(CancellationToken ct) => service.GetCompaniesAsync(ct);
    [Authorize(Policy = OrganizationPermissions.Companies.Default)]
    [HttpGet("{id:guid}")] public Task<CompanyDetailDto> Get(Guid id, CancellationToken ct) => service.GetCompanyAsync(id, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.Create)]
    [HttpPost] public Task<CompanyDto> Create(CreateCompanyInput input, CancellationToken ct) => service.CreateCompanyAsync(input, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.CreateBranch)]
    [HttpPost("{companyId:guid}/branches")] public Task<BranchDto> CreateBranch(Guid companyId, CreateBranchInput input, CancellationToken ct) => service.CreateBranchAsync(companyId, input, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.SetMainBranch)]
    [HttpPut("{companyId:guid}/main-branch")] public Task SetMain(Guid companyId, Guid branchId, CancellationToken ct) => service.SetMainBranchAsync(companyId, branchId, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.DeleteBranch)]
    [HttpDelete("{companyId:guid}/branches/{branchId:guid}")] public Task DeleteBranch(Guid companyId, Guid branchId, CancellationToken ct) => service.DeleteBranchAsync(companyId, branchId, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.AssignGroup)]
    [HttpPut("{companyId:guid}/group")] public Task AssignGroup(Guid companyId, Guid groupId, CancellationToken ct) => service.AssignGroupAsync(companyId, groupId, ct);
}
[Authorize]
[Route("/api/organization/companyGroups")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CompanyGroupsController(IOrganizationService service) : RamshaApiController
{
    [Authorize(Policy = OrganizationPermissions.CompanyGroups.Default)]
    [HttpGet] public Task<IReadOnlyList<CompanyGroupDto>> Get(CancellationToken ct) => service.GetGroupsAsync(ct);
    [Authorize(Policy = OrganizationPermissions.CompanyGroups.Create)]
    [HttpPost] public Task<CompanyGroupDto> Create(CreateCompanyGroupInput input, CancellationToken ct) => service.CreateGroupAsync(input, ct);
    [Authorize(Policy = OrganizationPermissions.CompanyGroups.Delete)]
    [HttpDelete("{id:guid}")] public Task Delete(Guid id, CancellationToken ct) => service.DeleteGroupAsync(id, ct);
}
[Authorize]
[Route("/api/organization/organizationAccess")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class OrganizationAccessController(IOrganizationAccessService service) : RamshaApiController
{
    [Authorize(Policy = OrganizationPermissions.Access.ManageGlobal)]
    [HttpPut("global")] public Task GrantGlobal(Guid targetUserId, CancellationToken ct) => service.GrantGlobalAsync(targetUserId, ct);
    [Authorize(Policy = OrganizationPermissions.Access.ManageGlobal)]
    [HttpDelete("global")] public Task RevokeGlobal(Guid targetUserId, CancellationToken ct) => service.RevokeGlobalAsync(targetUserId, ct);
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpPut("companies/{companyId:guid}")] public Task SetCompanyAccess(Guid companyId, Guid targetUserId, SetCompanyAccessRequest input, CancellationToken ct) => service.SetCompanyAccessAsync(targetUserId, companyId, input, ct);
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpDelete("companies/{companyId:guid}")] public Task RevokeCompanyAccess(Guid companyId, Guid targetUserId, CancellationToken ct) => service.RevokeCompanyAccessAsync(targetUserId, companyId, ct);
}
[Authorize]
[Route("/api/organization/myOrganizationAccess")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MyOrganizationAccessController(IOrganizationAccessService service) : RamshaApiController
{
    [HttpGet("companies")] public Task<IReadOnlyList<OrganizationScopeCompanyInfo>> Companies(CancellationToken ct) => service.GetMyCompaniesAsync(ct);
    [HttpGet("companies/{companyId:guid}/branches")] public Task<IReadOnlyList<OrganizationScopeBranchInfo>> Branches(Guid companyId, CancellationToken ct) => service.GetMyBranchesAsync(companyId, ct);
}
