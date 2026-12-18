using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Api;

[Authorize]
[Route("/api/organization/companies/{companyId:guid}/members")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CompanyMembershipsController(ICompanyMembershipQueryService queries,
    ICompanyMembershipService members) : RamshaApiController
{
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpGet("candidates")]
    public Task<IReadOnlyList<CompanyMemberUserDto>> Candidates(Guid companyId, string? search, int take = 25, CancellationToken ct = default, Guid? branchId = null)
        => branchId.HasValue ? queries.SearchUsersForBranchAsync(companyId, branchId.Value, search, take, ct)
            : queries.SearchUsersAsync(companyId, search, take, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("branches")]
    public Task<IReadOnlyList<CompanyMemberBranchDto>> Branches(Guid companyId, CancellationToken ct, Guid? branchId = null)
        => branchId.HasValue ? queries.GetBranchesForScopeAsync(companyId, branchId.Value, ct) : queries.GetBranchesAsync(companyId, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet]
    public Task<CompanyMemberPageDto> Get(Guid companyId, [FromQuery] CompanyMemberQuery query, CancellationToken ct)
        => queries.GetMembersAsync(companyId, query, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("{userId:guid}")]
    public Task<CompanyMemberDto> GetMember(Guid companyId, Guid userId, CancellationToken ct, Guid? branchId = null)
        => branchId.HasValue ? queries.GetBranchMemberAsync(companyId, branchId.Value, userId, ct) : queries.GetMemberAsync(companyId, userId, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpPost]
    public Task Add(Guid companyId, AddCompanyMemberInput input, CancellationToken ct)
        => members.AddAsync(companyId, input, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpPost("{userId:guid}/access/preview")]
    public Task<CompanyMemberAccessPreviewDto> PreviewAccess(Guid companyId, Guid userId, SetCompanyAccessRequest input, CancellationToken ct)
        => members.PreviewAccessChangeAsync(companyId, userId, input, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpPut("{userId:guid}/access")]
    public Task UpdateAccess(Guid companyId, Guid userId, UpdateCompanyMemberAccessInput input, CancellationToken ct)
        => members.UpdateAccessAsync(companyId, userId, input, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpDelete("{userId:guid}")]
    public Task Remove(Guid companyId, Guid userId, CancellationToken ct)
        => members.RemoveAsync(companyId, userId, ct);
}

[Authorize]
[Route("/api/organization/companies/{companyId:guid}/roles")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CompanyRolesController(ICompanyRoleQueryService roles) : RamshaApiController
{
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Default)]
    [HttpGet]
    public Task<IReadOnlyList<CompanyRoleOptionDto>> Search(Guid companyId, string? search, int take = 25, CancellationToken ct = default, Guid? branchId = null)
        => branchId.HasValue ? roles.SearchRolesForBranchAsync(companyId, branchId.Value, search, take, ct)
            : roles.SearchRolesAsync(companyId, search, take, ct);

    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("{roleId:guid}/members")]
    public Task<CompanyMemberPageDto> Members(Guid companyId, Guid roleId, Guid? branchId,
        int pageNumber = 1, int pageSize = 25, CancellationToken ct = default)
        => roles.GetMembersAsync(companyId, roleId, branchId, pageNumber, pageSize, ct);
}
