using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;

namespace Ramsha.Organization.Application;

/// <summary>
/// Trusted bulk enrichment. The calling application service authorizes visibility first.
/// </summary>
public sealed class OrganizationAssignmentEnricher(
    IRepository<Company> companies,
    IRepository<Branch> branches,
    IUserFinder<Guid> users,
    IRoleFinder<Guid> roles)
{
    /// <summary>Enriches scoped role assignment rows with company, branch, role, and optional user display names.</summary>
    public async Task<IReadOnlyList<OrganizationRoleAssignmentListItemDto>> EnrichAsync(
        IReadOnlyList<OrganizationRoleAssignmentDto> rows,
        DateTimeOffset now,
        bool includeUsers,
        CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var companyIds = rows.Select(x => x.CompanyId).Distinct().ToArray();
        var branchIds = rows.Where(x => x.BranchId.HasValue).Select(x => x.BranchId!.Value).Distinct().ToArray();
        var roleIds = rows.Select(x => x.RoleId).Distinct().ToArray();
        var userIds = rows.Select(x => x.UserId).Distinct().ToArray();
        // Sequential bulk reads support both shared and separately configured module databases.
        var companyInfo = (await companies.ReadOnlyListAsync(x => companyIds.Contains(x.Id), cancellationToken: ct)).ToDictionary(x => x.Id);
        var branchInfo = (await branches.ReadOnlyListAsync(x => branchIds.Contains(x.Id), cancellationToken: ct)).ToDictionary(x => (x.CompanyId, x.Id));
        var roleInfo = (await roles.FindByIdsAsync(roleIds, ct)).ToDictionary(x => x.Id);
        var userInfo = includeUsers ? (await users.FindByIdsAsync(userIds, ct)).ToDictionary(x => x.Id) : [];
        return rows.Select(x =>
        {
            companyInfo.TryGetValue(x.CompanyId, out var company);
            var branch = x.BranchId.HasValue ? branchInfo.GetValueOrDefault((x.CompanyId, x.BranchId.Value)) : null;
            var user = userInfo.GetValueOrDefault(x.UserId);
            return new OrganizationRoleAssignmentListItemDto(
                x.Id,
                x.UserId,
                user?.UserName,
                user?.Email,
                x.RoleId,
                roleInfo.GetValueOrDefault(x.RoleId)?.Name,
                x.CompanyId,
                company?.Code,
                company?.DisplayName,
                x.BranchId,
                branch?.Code,
                branch?.DisplayName,
                x.IsActive,
                x.ExpiresAtUtc,
                x.IsActive && (!x.ExpiresAtUtc.HasValue || x.ExpiresAtUtc.Value > now));
        }).ToArray();
    }
}
