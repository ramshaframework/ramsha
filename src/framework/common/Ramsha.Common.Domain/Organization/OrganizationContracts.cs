namespace Ramsha.Common.Domain;

public interface ICompanyOwned { Guid? CompanyId { get; set; } }
public interface IBranchOwned { Guid? BranchId { get; set; } }
public sealed record OrganizationContext(Guid? CompanyId, Guid? BranchId);
public interface ICurrentOrganization
{
    Guid? CompanyId { get; }
    Guid? BranchId { get; }
    Guid RequireCompanyId();
    Guid RequireBranchId();
    IDisposable Change(Guid? companyId, Guid? branchId = null);
}
public sealed record OrganizationScopeCompanyInfo(Guid Id, string Code, string DisplayName, bool IsActive);
public sealed record OrganizationScopeBranchInfo(Guid Id, Guid CompanyId, string Code, string DisplayName, bool IsActive);
public interface IOrganizationScopeAccessValidator
{
    Task<bool> HasScopeAccessAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);
    Task<bool> HasAllBranchesAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
    Task<bool> HasGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<OrganizationScopeCompanyInfo?> GetCompanyAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task<OrganizationScopeBranchInfo?> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetAccessibleCompaniesAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetAccessibleBranchesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
}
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
public interface IPermissionRevisionInvalidator
{
    Task BumpGlobalAsync(CancellationToken cancellationToken = default);
    Task BumpUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task BumpCompanyAsync(Guid companyId, CancellationToken cancellationToken = default);
}
public sealed class NullPermissionRevisionInvalidator : IPermissionRevisionInvalidator
{
    public Task BumpGlobalAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task BumpUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task BumpCompanyAsync(Guid companyId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
public interface IGlobalOrganizationAccessSeeder
{
    Task<bool> EnsureGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default);
}
public sealed class NullGlobalOrganizationAccessSeeder : IGlobalOrganizationAccessSeeder
{
    public Task<bool> EnsureGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
public interface IUserExistenceChecker
{
    Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default);
}
public class DefaultUserExistenceChecker : IUserExistenceChecker
{
    public Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
