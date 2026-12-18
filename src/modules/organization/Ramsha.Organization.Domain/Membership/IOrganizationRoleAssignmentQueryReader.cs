using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Domain;

/// <summary>Filtered database count/page over both assignment tables. Never joins an Identity database.</summary>
public interface IOrganizationRoleAssignmentQueryReader
{
    Task<PagedResultDto<OrganizationRoleAssignmentDto>> QueryAsync(OrganizationRoleAssignmentQuery query,
        DateTimeOffset utcNow, CancellationToken cancellationToken = default);
}
