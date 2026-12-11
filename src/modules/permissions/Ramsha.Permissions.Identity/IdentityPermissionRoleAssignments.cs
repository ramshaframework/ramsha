using Ramsha.Identity.Contracts;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Identity;

/// <summary>Unscoped Identity membership is used only by global/shared-role self-escalation checks.</summary>
public sealed class IdentityPermissionRoleAssignments(IIdentityDirectory<Guid> directory) : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Guid>>([]); }
    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => directory.HasRoleAsync(userId, roleId, cancellationToken);
}
