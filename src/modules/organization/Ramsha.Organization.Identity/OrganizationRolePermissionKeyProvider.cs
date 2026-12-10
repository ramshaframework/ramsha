using System.Security.Claims;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
namespace Ramsha.Organization.Identity;

/// <summary>Uses Ramsha's existing R resolver/store and exact RoleName keys.
/// Never falls back to unscoped role claims, including when no company is selected.</summary>
public sealed class OrganizationRolePermissionKeyProvider(ICurrentOrganization current,
    IOrganizationScopeAccessValidator access, IOrganizationRoleDirectory identity,
    IRepository<OrganizationRoleAssignment> assignments) : IRolePermissionKeyProvider
{
    public async Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal)
    {
        if (!principal.Identities.Any(x => x.IsAuthenticated) ||
            !Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) || userId == Guid.Empty ||
            current.CompanyId is not { } companyId || !await identity.IsActiveUserAsync(userId)) return [];
        var branchId = current.BranchId;
        if (branchId.HasValue ? !await access.HasScopeAccessAsync(userId, companyId, branchId)
            : !await access.HasAllBranchesAccessAsync(userId, companyId)) return [];
        var now = DateTimeOffset.UtcNow;
        var rows = await assignments.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId && x.IsActive &&
            (x.ExpiresAtUtc == null || x.ExpiresAtUtc > now) &&
            (branchId == null ? x.BranchId == null : x.BranchId == null || x.BranchId == branchId));
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in rows.Select(x => x.RoleId).Distinct())
            if (await identity.FindRoleAsync(id) is { } role) names.Add(role.Name);
        return names.ToArray();
    }
}
