using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Organization;

public sealed class OrganizationPermissionRoleAssignments(IOrganizationRoleAssignmentReader assignments) : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
        => assignments.FindCompanyRoleIdsAsync(userId, companyId, cancellationToken);
    public Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
        => assignments.FindBranchRoleIdsAsync(userId, companyId, branchId, cancellationToken);
}
