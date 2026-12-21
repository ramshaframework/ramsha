namespace Ramsha.Common.Domain;

/// <summary>
/// Fail-closed default <see cref="IOrganizationScopeAccessValidator"/> denying all scope access until overridden.
/// </summary>
public sealed class DefaultOrganizationScopeAccessValidator : IOrganizationScopeAccessValidator
{
    /// <inheritdoc />
    public Task<bool> HasScopeAccessAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    /// <inheritdoc />
    public Task<bool> HasAllBranchesAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    /// <inheritdoc />
    public Task<bool> HasGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    /// <inheritdoc />
    public Task<OrganizationScopeCompanyInfo?> GetCompanyAsync(Guid companyId, CancellationToken cancellationToken = default)
        => Task.FromResult<OrganizationScopeCompanyInfo?>(null);

    /// <inheritdoc />
    public Task<OrganizationScopeBranchInfo?> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
        => Task.FromResult<OrganizationScopeBranchInfo?>(null);

    /// <inheritdoc />
    public Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetAccessibleCompaniesAsync(Guid userId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<OrganizationScopeCompanyInfo>>([]);

    /// <inheritdoc />
    public Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetAccessibleBranchesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<OrganizationScopeBranchInfo>>([]);
}

/// <summary>
/// No-op <see cref="IPermissionRevisionInvalidator"/> used when no permissions module is registered.
/// </summary>
public sealed class NullPermissionRevisionInvalidator : IPermissionRevisionInvalidator
{
    /// <inheritdoc />
    public Task BumpGlobalAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc />
    public Task BumpUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc />
    public Task BumpCompanyAsync(Guid companyId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

/// <summary>
/// No-op <see cref="IGlobalOrganizationAccessSeeder"/> returning <see langword="false"/>.
/// </summary>
public sealed class NullGlobalOrganizationAccessSeeder : IGlobalOrganizationAccessSeeder
{
    /// <inheritdoc />
    public Task<bool> EnsureGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
