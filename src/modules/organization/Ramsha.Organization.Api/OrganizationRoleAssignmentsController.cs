using Ramsha.Organization.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Api;

[Authorize]
[Route("/api/organization/role-assignments")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class OrganizationRoleAssignmentsController(IOrganizationRoleAssignmentService service) : RamshaApiController
{
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Default)]
    [HttpGet("query")]
    public Task<PagedResultDto<OrganizationRoleAssignmentListItemDto>> Query([FromQuery] OrganizationRoleAssignmentQuery query, CancellationToken ct)
        => service.QueryAsync(query, ct);
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Default)]
    [HttpGet] public Task<IReadOnlyList<OrganizationRoleAssignmentDto>> Get(Guid userId, Guid companyId, Guid? branchId, CancellationToken ct) => service.GetAsync(userId, companyId, branchId, ct);
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Manage)]
    [HttpPost] public Task<OrganizationRoleAssignmentDto> Create(CreateOrganizationRoleAssignment input, CancellationToken ct) => service.CreateAsync(input, ct);
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Manage)]
    [HttpPut("{id:guid}")] public Task<OrganizationRoleAssignmentDto> Update(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken ct) => service.UpdateAsync(id, input, ct);
    [Authorize(Policy = OrganizationPermissions.RoleAssignments.Manage)]
    [HttpDelete("{id:guid}")] public Task Delete(Guid id, CancellationToken ct) => service.DeleteAsync(id, ct);
}
