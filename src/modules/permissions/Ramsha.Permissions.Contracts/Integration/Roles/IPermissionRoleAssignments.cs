namespace Ramsha.Permissions.Contracts;

/// <summary>Role-link read port. Scope rules belong to the adapter, never to the Identity directory.</summary>
public interface IPermissionRoleAssignments
{
    Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
    /// <summary>Includes any live assignment that could make a shared-role grant affect this user.</summary>
    Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default);
}
