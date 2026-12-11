using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Application;

/// <summary>No scoped roles without an adapter; unknown shared-role membership is treated conservatively.</summary>
public sealed class DefaultPermissionRoleAssignments : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Guid>>([]);
    // Without membership information, enforce the self-escalation ceiling rather than assuming the actor holds no roles.
    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
}
