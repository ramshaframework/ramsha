using Ramsha.Common.Domain;
using Ramsha.Identity.Contracts;
using Ramsha.Organization.Domain;

namespace Ramsha.Organization.Identity;

/// <summary>Organization owns cleanup of its links. Runs inside Identity's role deletion transaction.</summary>
public sealed class OrganizationRoleDeletionHandler(IRepository<OrganizationRoleAssignment> assignments) : IIdentityRoleDeletionHandler<Guid>
{
    public async Task OnDeletingAsync(Guid roleId, CancellationToken cancellationToken = default)
        => await assignments.DeleteRangeAsync(await assignments.GetListAsync(x => x.RoleId == roleId, cancellationToken: cancellationToken), cancellationToken: cancellationToken);
}
