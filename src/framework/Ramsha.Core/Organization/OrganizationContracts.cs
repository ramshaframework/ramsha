namespace Ramsha.Common.Domain;

/// <summary>
/// Marks an entity or resource scoped to a company identifier.
/// </summary>
public interface ICompanyOwned
{
    /// <summary>Gets or sets the owning company identifier.</summary>
    Guid? CompanyId { get; set; }
}

/// <summary>
/// Marks an entity or resource scoped to a branch identifier.
/// </summary>
public interface IBranchOwned
{
    /// <summary>Gets or sets the owning branch identifier.</summary>
    Guid? BranchId { get; set; }
}

/// <summary>
/// Immutable ambient company and optional branch selection.
/// </summary>
public sealed record OrganizationContext(Guid? CompanyId, Guid? BranchId);

/// <summary>
/// Exposes and scopes the ambient organization context for the current asynchronous flow.
/// </summary>
public interface ICurrentOrganization
{
    /// <summary>Gets the active company identifier, if set.</summary>
    Guid? CompanyId { get; }

    /// <summary>Gets the active branch identifier, if set.</summary>
    Guid? BranchId { get; }

    /// <summary>Returns <see cref="CompanyId"/> or throws if no company context is active.</summary>
    Guid RequireCompanyId();

    /// <summary>Returns <see cref="BranchId"/> or throws if no branch context is active.</summary>
    Guid RequireBranchId();

    /// <summary>Temporarily changes the ambient organization selection until the returned handle is disposed.</summary>
    IDisposable Change(Guid? companyId, Guid? branchId = null);
}

/// <summary>
/// Minimal company metadata used during organization scope validation.
/// </summary>
public sealed record OrganizationScopeCompanyInfo(Guid Id, string Code, string DisplayName, bool IsActive);

/// <summary>
/// Minimal branch metadata used during organization scope validation.
/// </summary>
public sealed record OrganizationScopeBranchInfo(Guid Id, Guid CompanyId, string Code, string DisplayName, bool IsActive);

/// <summary>
/// Validates whether a user may access specific organization scopes and enumerates accessible companies/branches.
/// </summary>
public interface IOrganizationScopeAccessValidator
{
    /// <summary>Returns <see langword="true"/> if <paramref name="userId"/> can access the specified company and optional branch.</summary>
    Task<bool> HasScopeAccessAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> if <paramref name="userId"/> can access all branches in <paramref name="companyId"/>.</summary>
    Task<bool> HasAllBranchesAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> if <paramref name="userId"/> holds global cross-company access.</summary>
    Task<bool> HasGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Returns metadata for <paramref name="companyId"/> if it exists.</summary>
    Task<OrganizationScopeCompanyInfo?> GetCompanyAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Returns metadata for <paramref name="branchId"/> under <paramref name="companyId"/> if it exists.</summary>
    Task<OrganizationScopeBranchInfo?> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default);

    /// <summary>Lists companies accessible to <paramref name="userId"/>.</summary>
    Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetAccessibleCompaniesAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Lists branches in <paramref name="companyId"/> accessible to <paramref name="userId"/>.</summary>
    Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetAccessibleBranchesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Signals cached permission evaluations to invalidate globally, per user, or per company.
/// </summary>
public interface IPermissionRevisionInvalidator
{
    /// <summary>Invalidates all cached permission revisions globally.</summary>
    Task BumpGlobalAsync(CancellationToken cancellationToken = default);

    /// <summary>Invalidates cached permission revisions for <paramref name="userId"/>.</summary>
    Task BumpUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Invalidates cached permission revisions for <paramref name="companyId"/>.</summary>
    Task BumpCompanyAsync(Guid companyId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Ensures a bootstrap administrator user has global organization access when supported.
/// </summary>
public interface IGlobalOrganizationAccessSeeder
{
    /// <summary>Grants global organization access to <paramref name="userId"/> if not already present.</summary>
    Task<bool> EnsureGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default);
}
