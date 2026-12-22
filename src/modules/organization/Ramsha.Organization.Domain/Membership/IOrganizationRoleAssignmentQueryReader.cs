using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Domain;

/// <summary>
/// Filtered database count/page over both assignment tables. Never joins an Identity database.
/// </summary>
public interface IOrganizationRoleAssignmentQueryReader
{
    /// <summary>Executes a paged query across company and branch role assignment tables.</summary>
    Task<PagedResultDto<OrganizationRoleAssignmentDto>> QueryAsync(
        OrganizationRoleAssignmentQuery query,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken = default);
}
