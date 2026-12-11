using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Identity;

/// <summary>Unscoped Identity membership is used only by global/shared-role self-escalation checks.</summary>
public sealed class IdentityPermissionRoleAssignments(IUserFinder<Guid> users) : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Guid>>([]); }
    public Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Guid>>([]); }
    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => users.HasRoleAsync(userId, roleId, cancellationToken);
}
