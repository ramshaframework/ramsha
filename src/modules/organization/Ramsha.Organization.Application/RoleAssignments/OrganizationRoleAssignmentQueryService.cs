using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;

namespace Ramsha.Organization.Application;

/// <summary>
/// Trusted query component; authorization belongs to OrganizationRoleAssignmentService.
/// </summary>
public sealed class OrganizationRoleAssignmentQueryService(
    IOrganizationRoleAssignmentQueryReader reader,
    OrganizationAssignmentEnricher enricher)
{
    /// <summary>Executes a paged query and enriches rows with display metadata.</summary>
    public async Task<PagedResultDto<OrganizationRoleAssignmentListItemDto>> QueryAsync(
        OrganizationRoleAssignmentQuery query,
        CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var page = await reader.QueryAsync(query, now, ct);
        return new(page.TotalCount, page.PageNumber, page.PageSize, await enricher.EnrichAsync(page.Items, now, true, ct));
    }
}
