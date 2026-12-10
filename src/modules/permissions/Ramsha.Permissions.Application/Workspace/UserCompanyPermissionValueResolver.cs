using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Shared;
using Ramsha.Permissions.Contracts;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
namespace Ramsha.Permissions.Application;
/// <summary>
/// Direct user permission grants scoped to a company and all of its branches (<c>UC</c>).
/// Reads the target user from <see cref="PermissionResolveContext.Principal"/> (never a
/// separate CurrentUser) and reads the validated organization scope from
/// <see cref="ICurrentOrganization"/>. Missing grants return <see cref="PermissionStatus.None"/>.
/// </summary>
public sealed class UserCompanyPermissionValueResolver(IServiceProvider services)
    : PermissionValueResolver(PermissionProviderNames.UserCompany)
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
        if (!companyId.HasValue || companyId.Value == Guid.Empty)

            return PermissionStatus.None;
        var branchId = currentOrganization.BranchId;
        if (!await evaluationCache.IsActiveUserAsync(userId))
            return PermissionStatus.None;
        // Independently verify target principal's membership in the company (and branch, if active).
        if (branchId.HasValue ? !await evaluationCache.HasScopeAccessAsync(userId, companyId.Value, branchId)
            : !await evaluationCache.HasAllBranchesAccessAsync(userId, companyId.Value))
            return PermissionStatus.None;
        var providerKey = ScopedPermissionKey.BuildUserCompany(userId, companyId.Value);
        var assigned = await store.IsAssignedAsync(
            context.Permission.Name,
            PermissionProviderNames.UserCompany,
            providerKey);
        return assigned ? PermissionStatus.Allow : PermissionStatus.None;
    }
}
