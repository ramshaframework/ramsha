namespace Ramsha.Permissions.Contracts;

/// <summary>Request-scoped user liveness, organization access and scoped role-name reads.
/// Implementations validate membership before exposing role names; this contract grants no access.</summary>
public interface IScopedPermissionEvaluation
{
    /// <summary>Checks whether <paramref name="userId"/> exists and is not locked out.</summary>
    Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Checks whether <paramref name="userId"/> has access to the requested company or branch scope.</summary>
    Task<bool> HasScopeAccessAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);

    /// <summary>Checks whether <paramref name="userId"/> has access to all branches in <paramref name="companyId"/>.</summary>
    Task<bool> HasAllBranchesAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Returns distinct role names assigned to the user at the company level.</summary>
    Task<IReadOnlyList<string>> GetCompanyRoleNamesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Returns distinct role names assigned to the user at the branch level.</summary>
    Task<IReadOnlyList<string>> GetBranchRoleNamesAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);

    /// <summary>Returns company-level role names applicable when evaluating access within <paramref name="branchId"/>.</summary>
    Task<IReadOnlyList<string>> GetCompanyRolesForBranchAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
}
