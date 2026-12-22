using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Domain;

/// <summary>
/// No shared positive cache: membership removal is visible to the next operation.
/// </summary>
public class OrganizationScopeAccessValidator(
    IRepository<Company> companies,
    IRepository<Branch> branches,
    IRepository<GlobalOrganizationAccess> global,
    IRepository<UserCompanyAccess> memberships,
    IRepository<UserBranchAccess> branchMemberships) : IOrganizationScopeAccessValidator
{
    /// <inheritdoc />
    public async Task<bool> HasGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default)
        => userId != Guid.Empty && await global.AnyAsync(x => x.UserId == userId, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> HasAllBranchesAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
        => userId != Guid.Empty && await companies.AnyAsync(x => x.Id == companyId && x.IsActive, cancellationToken) &&
            (await HasGlobalAccessAsync(userId, cancellationToken) || await memberships.AnyAsync(x => x.UserId == userId && x.CompanyId == companyId && x.BranchAccessMode == BranchAccessMode.AllBranches, cancellationToken));

    /// <inheritdoc />
    public async Task<bool> HasScopeAccessAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
        {
            return false;
        }

        if (!await companies.AnyAsync(x => x.Id == companyId && x.IsActive, cancellationToken))
        {
            return false;
        }

        if (branchId.HasValue && !await branches.AnyAsync(x => x.Id == branchId && x.CompanyId == companyId && x.IsActive, cancellationToken))
        {
            return false;
        }

        if (await HasGlobalAccessAsync(userId, cancellationToken))
        {
            return true;
        }

        var membership = await memberships.ReadOnlyAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken);
        if (membership is null)
        {
            return false;
        }

        return !branchId.HasValue || membership.BranchAccessMode == BranchAccessMode.AllBranches ||
            await branchMemberships.AnyAsync(x => x.UserId == userId && x.CompanyId == companyId && x.BranchId == branchId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OrganizationScopeCompanyInfo?> GetCompanyAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var row = await companies.ReadOnlyAsync(x => x.Id == companyId, cancellationToken: cancellationToken);
        return row is null ? null : new(row.Id, row.Code, row.DisplayName, row.IsActive);
    }

    /// <inheritdoc />
    public async Task<OrganizationScopeBranchInfo?> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        var row = await branches.ReadOnlyAsync(x => x.CompanyId == companyId && x.Id == branchId, cancellationToken: cancellationToken);
        return row is null ? null : new(row.Id, row.CompanyId, row.Code, row.DisplayName, row.IsActive);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetAccessibleCompaniesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return [];
        }

        var rows = await companies.ReadOnlyListAsync(x => x.IsActive, cancellationToken: cancellationToken);
        var all = await HasGlobalAccessAsync(userId, cancellationToken);
        var ids = (await memberships.ReadOnlyListAsync(x => x.UserId == userId, cancellationToken: cancellationToken)).Select(x => x.CompanyId).ToHashSet();
        return rows.Where(x => all || ids.Contains(x.Id)).OrderBy(x => x.DisplayName).Select(x => new OrganizationScopeCompanyInfo(x.Id, x.Code, x.DisplayName, x.IsActive)).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetAccessibleBranchesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
    {
        if (!await HasScopeAccessAsync(userId, companyId, null, cancellationToken))
        {
            return [];
        }

        var all = await HasAllBranchesAccessAsync(userId, companyId, cancellationToken);
        var ids = (await branchMemberships.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken)).Select(x => x.BranchId).ToHashSet();
        return (await branches.ReadOnlyListAsync(x => x.CompanyId == companyId && x.IsActive, cancellationToken: cancellationToken))
            .Where(x => all || ids.Contains(x.Id)).OrderBy(x => x.DisplayName).Select(x => new OrganizationScopeBranchInfo(x.Id, x.CompanyId, x.Code, x.DisplayName, x.IsActive)).ToArray();
    }
}
