using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Api;

/// <summary>
/// API controller for querying and managing company memberships and branch access.
/// </summary>
[Authorize]
[Route("/api/organization/companies/{companyId:guid}/members")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CompanyMembershipsController(
    ICompanyMembershipQueryService queries,
    ICompanyMembershipService members) : RamshaApiController
{
    /// <summary>Searches users eligible to be added to the company or branch.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpGet("candidates")]
    public Task<IReadOnlyList<CompanyMemberUserDto>> Candidates(Guid companyId, string? search, int take = 25, CancellationToken ct = default, Guid? branchId = null)
        => branchId.HasValue
            ? queries.SearchUsersForBranchAsync(companyId, branchId.Value, search, take, ct)
            : queries.SearchUsersAsync(companyId, search, take, ct);

    /// <summary>Lists branches visible within the requested company or branch scope.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("branches")]
    public Task<IReadOnlyList<CompanyMemberBranchDto>> Branches(Guid companyId, CancellationToken ct, Guid? branchId = null)
        => branchId.HasValue ? queries.GetBranchesForScopeAsync(companyId, branchId.Value, ct) : queries.GetBranchesAsync(companyId, ct);

    /// <summary>Returns a paged list of company members matching the query filters.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet]
    public Task<CompanyMemberPageDto> Get(Guid companyId, [FromQuery] CompanyMemberQuery query, CancellationToken ct)
        => queries.GetMembersAsync(companyId, query, ct);

    /// <summary>Gets membership and role assignment details for a single user.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("{userId:guid}")]
    public Task<CompanyMemberDto> GetMember(Guid companyId, Guid userId, CancellationToken ct, Guid? branchId = null)
        => branchId.HasValue ? queries.GetBranchMemberAsync(companyId, branchId.Value, userId, ct) : queries.GetMemberAsync(companyId, userId, ct);

    /// <summary>Adds a user to the company with optional branch access and role assignments.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpPost]
    public Task Add(Guid companyId, AddCompanyMemberInput input, CancellationToken ct)
        => members.AddAsync(companyId, input, ct);

    /// <summary>Previews the version token and potentially affected roles for an access update.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpPost("{userId:guid}/access/preview")]
    public Task<CompanyMemberAccessPreviewDto> PreviewAccess(Guid companyId, Guid userId, SetCompanyAccessRequest input, CancellationToken ct)
        => members.PreviewAccessChangeAsync(companyId, userId, input, ct);

    /// <summary>Updates a member's explicit branch access using optimistic concurrency protection.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpPut("{userId:guid}/access")]
    public Task UpdateAccess(Guid companyId, Guid userId, UpdateCompanyMemberAccessInput input, CancellationToken ct)
        => members.UpdateAccessAsync(companyId, userId, input, ct);

    /// <summary>Removes a user's explicit membership from the company.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Manage)]
    [HttpDelete("{userId:guid}")]
    public Task Remove(Guid companyId, Guid userId, CancellationToken ct)
        => members.RemoveAsync(companyId, userId, ct);
}

/// <summary>
/// API controller for searching shared roles and listing members assigned to them within a company.
/// </summary>
[Authorize]
[Route("/api/organization/companies/{companyId:guid}/roles")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CompanyRolesController(ICompanyRoleQueryService roles) : RamshaApiController
{
    /// <summary>Searches shared role definitions usable in the company or branch scope.</summary>
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Default)]
    [HttpGet]
    public Task<IReadOnlyList<CompanyRoleOptionDto>> Search(Guid companyId, string? search, int take = 25, CancellationToken ct = default, Guid? branchId = null)
        => branchId.HasValue
            ? roles.SearchRolesForBranchAsync(companyId, branchId.Value, search, take, ct)
            : roles.SearchRolesAsync(companyId, search, take, ct);

    /// <summary>Returns a paged list of users assigned to a role within the company or branch.</summary>
    [Authorize(Policy = OrganizationPermissions.Access.Default)]
    [HttpGet("{roleId:guid}/members")]
    public Task<CompanyMemberPageDto> Members(
        Guid companyId,
        Guid roleId,
        Guid? branchId,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken ct = default)
        => roles.GetMembersAsync(companyId, roleId, branchId, pageNumber, pageSize, ct);
}
