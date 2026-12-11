using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Application;

/// <summary>No scoped roles without an adapter; unknown shared-role membership is treated conservatively.</summary>
public sealed class DefaultPermissionRoleAssignments : IPermissionRoleAssignments
{
    public Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Guid>>([]); }
    public Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Guid>>([]); }
    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
}
