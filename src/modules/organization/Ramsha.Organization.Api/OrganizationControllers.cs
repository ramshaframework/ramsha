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
    [Authorize(Policy = OrganizationPermissions.Companies.Update)]
    [HttpPut("{id:guid}")] public Task<CompanyDto> Update(Guid id, UpdateCompanyInput input, CancellationToken ct) => service.UpdateCompanyAsync(id, input, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.SetActive)]
    [HttpPut("{id:guid}/status")] public Task<CompanyDto> SetActive(Guid id, SetOrganizationActiveInput input, CancellationToken ct) => service.SetCompanyActiveAsync(id, input.IsActive, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.AssignGroup)]
    [HttpDelete("{companyId:guid}/group")] public Task RemoveGroup(Guid companyId, CancellationToken ct) => service.RemoveGroupAsync(companyId, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.Default)]
    [HttpGet("{companyId:guid}/branches")] public Task<IReadOnlyList<BranchDto>> GetBranches(Guid companyId, CancellationToken ct) => service.GetBranchesAsync(companyId, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.Default)]
    [HttpGet("{companyId:guid}/branches/{branchId:guid}")] public Task<BranchDto> GetBranch(Guid companyId, Guid branchId, CancellationToken ct) => service.GetBranchAsync(companyId, branchId, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.UpdateBranch)]
    [HttpPut("{companyId:guid}/branches/{branchId:guid}")] public Task<BranchDto> UpdateBranch(Guid companyId, Guid branchId, UpdateBranchInput input, CancellationToken ct) => service.UpdateBranchAsync(companyId, branchId, input, ct);
    [Authorize(Policy = OrganizationPermissions.Companies.SetBranchActive)]
    [HttpPut("{companyId:guid}/branches/{branchId:guid}/status")] public Task<BranchDto> SetBranchActive(Guid companyId, Guid branchId, SetOrganizationActiveInput input, CancellationToken ct) => service.SetBranchActiveAsync(companyId, branchId, input.IsActive, ct);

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
    [Authorize(Policy = OrganizationPermissions.CompanyGroups.Default)]
    [HttpGet("{id:guid}")] public Task<CompanyGroupDto> Get(Guid id, CancellationToken ct) => service.GetGroupAsync(id, ct);
    [Authorize(Policy = OrganizationPermissions.CompanyGroups.Update)]
    [HttpPut("{id:guid}")] public Task<CompanyGroupDto> Update(Guid id, UpdateCompanyGroupInput input, CancellationToken ct) => service.UpdateGroupAsync(id, input, ct);
    [Authorize(Policy = OrganizationPermissions.CompanyGroups.SetActive)]
    [HttpPut("{id:guid}/status")] public Task<CompanyGroupDto> SetActive(Guid id, SetOrganizationActiveInput input, CancellationToken ct) => service.SetGroupActiveAsync(id, input.IsActive, ct);
}
[Authorize]
[Route("/api/organization/organizationAccess")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class OrganizationAccessController(IOrganizationAccessService service) : RamshaApiController
{
    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("users")]
    public Task<PagedResultDto<UserOrganizationAccessSummaryDto>> GetUsers([FromQuery] UserOrganizationAccessQuery query, CancellationToken ct)
        => service.GetUsersAsync(query, ct);
    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("users/{userId:guid}")]
    public Task<UserOrganizationAccessDetailDto> GetUser(Guid userId, CancellationToken ct)
        => service.GetUserAsync(userId, ct);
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
