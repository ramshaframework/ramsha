namespace Ramsha.Permissions.Contracts;

/// <summary>Request-scoped user liveness, organization access and scoped role-name reads.
/// Implementations validate membership before exposing role names; this contract grants no access.</summary>
public interface IScopedPermissionEvaluation
{
    Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasScopeAccessAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);
    Task<bool> HasAllBranchesAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetCompanyRoleNamesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetBranchRoleNamesAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetCompanyRolesForBranchAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
}
