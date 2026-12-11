namespace Ramsha.Common.Domain;

public sealed class DefaultOrganizationScopeAccessValidator : IOrganizationScopeAccessValidator
{
    public Task<bool> HasScopeAccessAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> HasAllBranchesAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> HasGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<OrganizationScopeCompanyInfo?> GetCompanyAsync(Guid companyId, CancellationToken cancellationToken = default) => Task.FromResult<OrganizationScopeCompanyInfo?>(null);
    public Task<OrganizationScopeBranchInfo?> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default) => Task.FromResult<OrganizationScopeBranchInfo?>(null);
    public Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetAccessibleCompaniesAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<OrganizationScopeCompanyInfo>>([]);
    public Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetAccessibleBranchesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<OrganizationScopeBranchInfo>>([]);
}

public sealed class NullPermissionRevisionInvalidator : IPermissionRevisionInvalidator
{
    public Task BumpGlobalAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task BumpUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task BumpCompanyAsync(Guid companyId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public sealed class NullGlobalOrganizationAccessSeeder : IGlobalOrganizationAccessSeeder
{
    public Task<bool> EnsureGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
