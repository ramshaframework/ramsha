using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Organization;

public sealed class OrganizationPermissionRoleAssignments(IOrganizationRoleAssignmentReader assignments) : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
        => assignments.FindEffectiveRoleIdsAsync(userId, companyId, branchId, cancellationToken);
    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => assignments.HasActiveRoleAssignmentAsync(userId, roleId, cancellationToken);
}
