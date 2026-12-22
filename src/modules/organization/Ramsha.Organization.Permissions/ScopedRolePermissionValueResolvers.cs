using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Organization.Permissions;

/// <summary>
/// Resolves company-scoped role (<c>RC</c>) permissions for the active organization.
/// </summary>
public sealed class RoleCompanyPermissionValueResolver(IServiceProvider services)
    : ScopedRolePermissionValueResolver(services, PermissionProviderNames.RoleCompany, false);

/// <summary>
/// Resolves branch-scoped role (<c>RCB</c>) permissions for the active company and branch.
/// </summary>
public sealed class RoleCompanyBranchPermissionValueResolver(IServiceProvider services)
    : ScopedRolePermissionValueResolver(services, PermissionProviderNames.RoleCompanyBranch, true);

/// <summary>
/// Company/branch role assignments share a company baseline with per-role branch
/// overrides. Never fall back to R/UserRole; a denial suppresses only the same role's RC.
/// </summary>
public abstract class ScopedRolePermissionValueResolver(IServiceProvider services, string provider, bool branchRequired)
    : PermissionValueResolver(provider)
{
    /// <inheritdoc />
    public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        var principal = context.Principal;
        if (principal?.Identities.Any(i => i.IsAuthenticated) != true ||
            !Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value, out var userId) || userId == Guid.Empty)
        {
            return PermissionStatus.None;
        }

        var cache = services.GetService<IScopedPermissionEvaluation>();
        var scope = services.GetService<ICurrentOrganization>();
        if (cache is null || scope?.CompanyId is not { } companyId || companyId == Guid.Empty || scope.BranchId == Guid.Empty || branchRequired && !scope.BranchId.HasValue)
        {
            return PermissionStatus.None;
        }

        if (!await cache.IsActiveUserAsync(userId) || (scope.BranchId.HasValue
            ? !await cache.HasScopeAccessAsync(userId, companyId, scope.BranchId)
            : !await cache.HasAllBranchesAccessAsync(userId, companyId)))
        {
            return PermissionStatus.None;
        }

        var policy = services.GetService<IPermissionPolicyAccessor>() is { } policies
            ? await policies.GetAsync()
            : PermissionPolicySnapshot.Default;
        if (!branchRequired && scope.BranchId.HasValue && !policy.RoleCompanyInheritance)
        {
            return PermissionStatus.None;
        }

        IReadOnlyList<string> names;
        if (scope.BranchId is { } branchId)
        {
            var companyNames = await cache.GetCompanyRolesForBranchAsync(userId, companyId, branchId);
            var branchNames = await cache.GetBranchRoleNamesAsync(userId, companyId, branchId);
            names = companyNames.Concat(branchNames).Distinct(StringComparer.Ordinal).ToArray();
        }
        else
        {
            names = await cache.GetCompanyRoleNamesAsync(userId, companyId);
        }

        var store = services.GetRequiredService<IPermissionStore>();
        foreach (var name in names)
        {
            var key = branchRequired
                ? ScopedPermissionKey.BuildRoleCompanyBranch(name, companyId, scope.BranchId!.Value)
                : ScopedPermissionKey.BuildRoleCompany(name, companyId);
            if (!branchRequired && scope.BranchId is { } selectedBranch &&
                await store.GetDirectStateAsync(
                    context.Permission.Name,
                    PermissionProviderNames.RoleCompanyBranch,
                    ScopedPermissionKey.BuildRoleCompanyBranch(name, companyId, selectedBranch)) == PermissionStatus.Deny)
            {
                continue;
            }

            if (await store.GetDirectStateAsync(context.Permission.Name, GetProviderName(), key) == PermissionStatus.Allow)
            {
                return PermissionStatus.Allow;
            }
        }

        return PermissionStatus.None;
    }
}
