using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Domain;

/// <summary>Separate live membership sources for RC and RCB. Callers enforce user/scope access.</summary>
public sealed class OrganizationRoleAssignmentReader(IRepository<RoleCompanyAssignment> companies, IRepository<RoleBranchAssignment> branches) : IOrganizationRoleAssignmentReader
{
    public async Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userId == Guid.Empty || companyId == Guid.Empty) return [];
        var now = DateTimeOffset.UtcNow;
        return (await companies.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId && x.IsActive &&
            (x.ExpiresAtUtc == null || x.ExpiresAtUtc > now), cancellationToken: cancellationToken)).Select(x => x.RoleId).Distinct().ToArray();
    }
    public async Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty) return [];
        var now = DateTimeOffset.UtcNow;
        return (await branches.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId && x.BranchId == branchId && x.IsActive &&
            (x.ExpiresAtUtc == null || x.ExpiresAtUtc > now), cancellationToken: cancellationToken)).Select(x => x.RoleId).Distinct().ToArray();
    }
}
