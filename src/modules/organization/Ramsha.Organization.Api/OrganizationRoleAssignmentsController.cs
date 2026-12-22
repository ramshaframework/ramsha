using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Api;

/// <summary>
/// API controller for querying and mutating scoped role assignments.
/// </summary>
[Authorize]
[Route("/api/organization/role-assignments")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class OrganizationRoleAssignmentsController(IOrganizationRoleAssignmentService service) : RamshaApiController
{
    /// <summary>Returns a paged list of scoped role assignments matching the query.</summary>
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Default)]
    [HttpGet("query")]
    public Task<PagedResultDto<OrganizationRoleAssignmentListItemDto>> Query([FromQuery] OrganizationRoleAssignmentQuery query, CancellationToken ct)
        => service.QueryAsync(query, ct);

    /// <summary>Lists role assignments for a user in a specific company or branch scope.</summary>
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Default)]
    [HttpGet]
    public Task<IReadOnlyList<OrganizationRoleAssignmentDto>> Get(Guid userId, Guid companyId, Guid? branchId, CancellationToken ct)
        => service.GetAsync(userId, companyId, branchId, ct);

    /// <summary>Creates a new scoped role assignment.</summary>
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Manage)]
    [HttpPost]
    public Task<OrganizationRoleAssignmentDto> Create(CreateOrganizationRoleAssignment input, CancellationToken ct)
        => service.CreateAsync(input, ct);

    /// <summary>Updates the active status or expiration of a scoped role assignment.</summary>
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Manage)]
    [HttpPut("{id:guid}")]
    public Task<OrganizationRoleAssignmentDto> Update(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken ct)
        => service.UpdateAsync(id, input, ct);

    /// <summary>Deletes a scoped role assignment.</summary>
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Manage)]
    [HttpDelete("{id:guid}")]
    public Task Delete(Guid id, CancellationToken ct) => service.DeleteAsync(id, ct);
}
