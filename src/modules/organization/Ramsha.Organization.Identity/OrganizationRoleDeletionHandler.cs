using Ramsha.Common.Domain;
using Ramsha.Identity.Contracts;
using Ramsha.Organization.Domain;

namespace Ramsha.Organization.Identity;

/// <summary>
/// Organization owns cleanup of its links. Runs inside Identity's role deletion transaction.
/// </summary>
public sealed class OrganizationRoleDeletionHandler(
    IRepository<RoleCompanyAssignment> companies,
    IRepository<RoleBranchAssignment> branches) : IIdentityRoleDeletionHandler<Guid>
{
    /// <inheritdoc />
    public async Task OnDeletingAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        await companies.DeleteRangeAsync(await companies.GetListAsync(x => x.RoleId == roleId, cancellationToken: cancellationToken), cancellationToken: cancellationToken);
        await branches.DeleteRangeAsync(await branches.GetListAsync(x => x.RoleId == roleId, cancellationToken: cancellationToken), cancellationToken: cancellationToken);
    }
}
