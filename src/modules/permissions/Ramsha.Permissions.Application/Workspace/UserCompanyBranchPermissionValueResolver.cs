using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Shared;
using Ramsha.Permissions.Contracts;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
namespace Ramsha.Permissions.Application;

/// <summary>
/// Direct user permission grants scoped to a specific branch inside a specific company (<c>UCB</c>).
/// Never grants in a company-only (<c>BranchId == null</c>) scope or across branches.
/// Missing grants return <see cref="PermissionStatus.None"/>.
/// </summary>
public sealed class UserCompanyBranchPermissionValueResolver(IServiceProvider services)
    : PermissionValueResolver(PermissionProviderNames.UserCompanyBranch)
{
    public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        var evaluationCache = services.GetService<ScopedPermissionEvaluationCache>();
        var currentOrganization = services.GetService<ICurrentOrganization>();
        var store = services.GetService<IPermissionStore>();
        if (evaluationCache is null || currentOrganization is null || store is null) return PermissionStatus.None;
        if (!PrincipalUserIdHelper.TryGetAuthenticatedUserId(context.Principal, out var userId))
            return PermissionStatus.None;
        var companyId = currentOrganization.CompanyId;
        var branchId = currentOrganization.BranchId;
        if (!companyId.HasValue || companyId.Value == Guid.Empty ||
            !branchId.HasValue || branchId.Value == Guid.Empty)
        {
            return PermissionStatus.None;
        }
        if (!await evaluationCache.IsActiveUserAsync(userId))
            return PermissionStatus.None;
        // Verifies active company, active branch belonging to that company, and user membership.
        if (!await evaluationCache.HasScopeAccessAsync(userId, companyId.Value, branchId.Value))
            return PermissionStatus.None;
        var providerKey = ScopedPermissionKey.BuildUserCompanyBranch(userId, companyId.Value, branchId.Value);
        var assigned = await store.IsAssignedAsync(
            context.Permission.Name,
            PermissionProviderNames.UserCompanyBranch,
            providerKey);
        return assigned ? PermissionStatus.Allow : PermissionStatus.None;
    }
}
