using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Api;

[Authorize]
[Route("/api/organization/role-assignments")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class OrganizationRoleAssignmentsController(IServiceProvider services) : RamshaApiController
{
    private IOrganizationRoleAssignmentService service =>
        services.GetService<IOptions<OrganizationRoleAssignmentOptions>>()?.Value.Enabled == true
            ? services.GetRequiredService<IOrganizationRoleAssignmentService>()
            : throw new RamshaErrorException(RamshaResultStatus.NotFound);

    [HttpGet] public Task<IReadOnlyList<OrganizationRoleAssignmentDto>> Get(Guid userId, Guid companyId, Guid? branchId, CancellationToken ct) => service.GetAsync(userId, companyId, branchId, ct);
    [HttpPost] public Task<OrganizationRoleAssignmentDto> Create(CreateOrganizationRoleAssignment input, CancellationToken ct) => service.CreateAsync(input, ct);
    [HttpPut("{id:guid}")] public Task<OrganizationRoleAssignmentDto> Update(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken ct) => service.UpdateAsync(id, input, ct);
    [HttpDelete("{id:guid}")] public Task Delete(Guid id, CancellationToken ct) => service.DeleteAsync(id, ct);
}
