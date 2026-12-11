using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Organization;

public sealed class OrganizationPermissionRoleAssignments(IOrganizationRoleAssignmentReader assignments, IUserFinder<Guid> users) : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
        => assignments.FindCompanyRoleIdsAsync(userId, companyId, cancellationToken);
    public Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
        => assignments.FindBranchRoleIdsAsync(userId, companyId, branchId, cancellationToken);
    public async Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => await users.HasRoleAsync(userId, roleId, cancellationToken) ||
            await assignments.HasActiveRoleAssignmentAsync(userId, roleId, cancellationToken);
}
