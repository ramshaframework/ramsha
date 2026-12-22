using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Organization.Permissions;

/// <summary>
/// Company-wide direct user grants, including the selected branch when present.
/// </summary>
public sealed class UserCompanyPermissionValueResolver(IServiceProvider services)
    : ScopedUserPermissionValueResolver(services, PermissionProviderNames.UserCompany, branchRequired: false);

/// <summary>
/// Direct user grants for one exact branch, never for a branchless request.
/// </summary>
public sealed class UserCompanyBranchPermissionValueResolver(IServiceProvider services)
    : ScopedUserPermissionValueResolver(services, PermissionProviderNames.UserCompanyBranch, branchRequired: true);

/// <summary>
/// Shared scope/liveness check for UC and UCB. Merely discovering this assembly must not activate either provider.
/// </summary>
public abstract class ScopedUserPermissionValueResolver(IServiceProvider services, string providerName, bool branchRequired)
    : PermissionValueResolver(providerName)
{
    /// <inheritdoc />
    public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        var principal = context.Principal;
        if (principal?.Identities.Any(i => i.IsAuthenticated) != true ||
            !Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value, out var userId) ||
            userId == Guid.Empty)
        {
            return PermissionStatus.None;
        }

        // Authorization discovers resolver types even when their optional module is
        // inactive. Resolve the optional evaluation contract only at that boundary;
        // do not make contract-only hosts activate Application services merely to satisfy discovery.
        var evaluation = services.GetService<IScopedPermissionEvaluation>();
        var current = services.GetService<ICurrentOrganization>();
        if (evaluation is null || current?.CompanyId is not { } companyId || companyId == Guid.Empty)
        {
            return PermissionStatus.None;
        }

        var branchId = current.BranchId;
        if (branchId == Guid.Empty || branchRequired && !branchId.HasValue)
        {
            return PermissionStatus.None;
        }

        if (!await evaluation.IsActiveUserAsync(userId))
        {
            return PermissionStatus.None;
        }

        if (branchId.HasValue
            ? !await evaluation.HasScopeAccessAsync(userId, companyId, branchId)
            : !await evaluation.HasAllBranchesAccessAsync(userId, companyId))
        {
            return PermissionStatus.None;
        }

        var policy = services.GetService<IPermissionPolicyAccessor>() is { } policies
            ? await policies.GetAsync()
            : PermissionPolicySnapshot.Default;
        if (!branchRequired && branchId.HasValue && !policy.UserCompanyInheritance)
        {
            return PermissionStatus.None;
        }

        var key = branchRequired
            ? ScopedPermissionKey.BuildUserCompanyBranch(userId, companyId, branchId!.Value)
            : ScopedPermissionKey.BuildUserCompany(userId, companyId);
        var store = services.GetRequiredService<IPermissionStore>();
        if (!branchRequired && branchId.HasValue &&
            await store.GetDirectStateAsync(
                context.Permission.Name,
                PermissionProviderNames.UserCompanyBranch,
                ScopedPermissionKey.BuildUserCompanyBranch(userId, companyId, branchId.Value)) == PermissionStatus.Deny)
        {
            return PermissionStatus.None; // Suppress UC only; never veto a role or global grant.
        }

        return await store.GetDirectStateAsync(context.Permission.Name, GetProviderName(), key) == PermissionStatus.Allow
            ? PermissionStatus.Allow
            : PermissionStatus.None;
    }
}
