using System.Security.Claims;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Identity;

/// <summary>Uses Ramsha's existing R resolver/store and exact RoleName keys.
/// Contributes scoped memberships only; the independent global role source remains active.</summary>
public sealed class OrganizationRolePermissionKeyProvider(ICurrentOrganization current,
    IOrganizationScopeAccessValidator access, IUserFinder<Guid> users, IRoleFinder<Guid> roles,
    IOrganizationRoleAssignmentReader assignments) : IScopedRolePermissionKeyProvider
{
    public async Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal)
    {
        if (!principal.Identities.Any(x => x.IsAuthenticated) ||
            !Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) || userId == Guid.Empty ||
            current.CompanyId is not { } companyId || await users.FindAsync(userId) is not { IsLockedOut: false }) return [];
        var branchId = current.BranchId;
        if (branchId.HasValue ? !await access.HasScopeAccessAsync(userId, companyId, branchId)
            : !await access.HasAllBranchesAccessAsync(userId, companyId)) return [];
        var roleIds = await assignments.FindEffectiveRoleIdsAsync(userId, companyId, branchId);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in roleIds)
            if (await roles.FindAsync(id) is { Name: not null } role) names.Add(role.Name);
        return names.ToArray();
    }
}
