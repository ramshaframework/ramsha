namespace Ramsha.Permissions.Contracts;

/// <summary>Scoped role-access read port only. Global membership is queried through IUserFinder.</summary>
public interface IPermissionRoleAssignments
{
    Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
}
