using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Shared;
namespace Ramsha.Permissions.Organization;

public sealed class RoleCompanyPermissionValueResolver(IServiceProvider services)
    : ScopedRolePermissionValueResolver(services, PermissionProviderNames.RoleCompany, false);
public sealed class RoleCompanyBranchPermissionValueResolver(IServiceProvider services)
    : ScopedRolePermissionValueResolver(services, PermissionProviderNames.RoleCompanyBranch, true);

/// <summary>RC/RCB read only their own memberships and grant keys; never fall back to R or UserRole.</summary>
public abstract class ScopedRolePermissionValueResolver(IServiceProvider services, string provider, bool branchRequired) : PermissionValueResolver(provider)
{
    public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        var principal = context.Principal;
        if (principal?.Identities.Any(i => i.IsAuthenticated) != true ||
            !Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value, out var userId) || userId == Guid.Empty)
            return PermissionStatus.None;
        var cache = services.GetService<ScopedPermissionEvaluationCache>();
        var scope = services.GetService<ICurrentOrganization>();
        if (cache is null || scope?.CompanyId is not { } companyId || companyId == Guid.Empty || scope.BranchId == Guid.Empty || branchRequired && !scope.BranchId.HasValue)
            return PermissionStatus.None;
        if (!await cache.IsActiveUserAsync(userId) || (scope.BranchId.HasValue
            ? !await cache.HasScopeAccessAsync(userId, companyId, scope.BranchId)
            : !await cache.HasAllBranchesAccessAsync(userId, companyId))) return PermissionStatus.None;
        var names = branchRequired ? await cache.GetBranchRoleNamesAsync(userId, companyId, scope.BranchId!.Value)
            : scope.BranchId.HasValue ? await cache.GetCompanyRolesForBranchAsync(userId, companyId, scope.BranchId.Value)
            : await cache.GetCompanyRoleNamesAsync(userId, companyId);
        var store = services.GetRequiredService<IPermissionStore>();
        foreach (var name in names)
        {
            var key = branchRequired ? ScopedPermissionKey.BuildRoleCompanyBranch(name, companyId, scope.BranchId!.Value)
                : ScopedPermissionKey.BuildRoleCompany(name, companyId);
            if (await store.IsAssignedAsync(context.Permission.Name, GetProviderName(), key)) return PermissionStatus.Allow;
        }
        return PermissionStatus.None;
    }
}
