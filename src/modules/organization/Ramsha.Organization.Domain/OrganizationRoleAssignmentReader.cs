using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Domain;

/// <summary>Single source for active/expiry and company-wide versus exact-branch role link semantics.</summary>
public sealed class OrganizationRoleAssignmentReader(IRepository<OrganizationRoleAssignment> assignments) : IOrganizationRoleAssignmentReader
{
    public async Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty) return [];
        var now = DateTimeOffset.UtcNow;
        var rows = await assignments.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId && x.IsActive &&
            (x.ExpiresAtUtc == null || x.ExpiresAtUtc > now) &&
            (branchId == null ? x.BranchId == null : x.BranchId == null || x.BranchId == branchId), cancellationToken: cancellationToken);
        return rows.Select(x => x.RoleId).Distinct().ToArray();
    }

    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || roleId == Guid.Empty) return Task.FromResult(false);
        var now = DateTimeOffset.UtcNow;
        return assignments.AnyAsync(x => x.UserId == userId && x.RoleId == roleId && x.IsActive &&
            (x.ExpiresAtUtc == null || x.ExpiresAtUtc > now), cancellationToken);
    }
}
