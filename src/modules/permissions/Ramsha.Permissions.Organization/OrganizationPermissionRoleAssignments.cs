using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Organization;

public sealed class OrganizationPermissionRoleAssignments(IOrganizationRoleAssignmentReader assignments, IUserFinder<Guid> users) : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
        => assignments.FindEffectiveRoleIdsAsync(userId, companyId, branchId, cancellationToken);
    public async Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => await users.HasRoleAsync(userId, roleId, cancellationToken) ||
            await assignments.HasActiveRoleAssignmentAsync(userId, roleId, cancellationToken);
}
