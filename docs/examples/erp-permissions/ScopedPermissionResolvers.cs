// ERP integration example, NOT part of Ramsha's shipped/default services.
// Copy into the ERP and implement the two contracts against its current scope and role assignments.
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;

namespace Erp.Examples.Permissions;

public sealed record ErpPermissionScope(Guid CompanyId, Guid? BranchId);

public interface IErpPermissionScopeReader
{
    // Return null for missing/forbidden company, invalid branch-company relationship,
    // or inaccessible scope. Validate for THIS user, not just the request header.
    // BranchId=null explicitly means company-wide/all branches, not a wildcard lookup.
    Task<ErpPermissionScope?> GetValidatedAsync(string userId);
}

public interface IErpScopedRoleReader
{
    // Query scoped user-role assignments, NOT unscoped role claims/Identity UserRoles.
    // CompanyId must match. With a branch: company-wide OR exact-branch assignments.
    // Without a branch: company-wide assignments ONLY. Return stable role IDs.
    Task<IReadOnlyList<string>> GetRoleIdsAsync(string userId, ErpPermissionScope scope);
}

public static class ErpPermissionKeys
{
    // One canonical format shared by assignment, lookup, revocation and management UI.
    public static string UserCompany(string userId, Guid companyId)
        => $"v1:u={Uri.EscapeDataString(userId)};c={companyId:N}";

    public static string UserBranch(string userId, Guid companyId, Guid branchId)
        => $"{UserCompany(userId, companyId)};b={branchId:N}";
}

public abstract class ErpScopedPermissionValueResolver(
    string providerName,
    IErpPermissionScopeReader scopes,
    IPermissionStore store) : PermissionValueResolver(providerName)
{
    protected IPermissionStore Store { get; } = store;

    public sealed override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        var userId = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (context.Principal?.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(userId))
            return PermissionStatus.None;

        var scope = await scopes.GetValidatedAsync(userId);
        if (scope is null || scope.CompanyId == Guid.Empty || scope.BranchId == Guid.Empty)
            return PermissionStatus.Deny;

        return await ResolveInScopeAsync(context.Permission.Name, userId, scope);
    }

    protected abstract Task<PermissionStatus> ResolveInScopeAsync(
        string permissionName, string userId, ErpPermissionScope scope);
}

public sealed class ErpRolePermissionValueResolver(
    IErpPermissionScopeReader scopes,
    IErpScopedRoleReader roles,
    IPermissionStore store) : ErpScopedPermissionValueResolver("R", scopes, store)
{
    protected override async Task<PermissionStatus> ResolveInScopeAsync(
        string permissionName, string userId, ErpPermissionScope scope)
    {
        var roleIds = await roles.GetRoleIdsAsync(userId, scope);
        foreach (var roleId in roleIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal))
        {
            if (await Store.IsAssignedAsync(permissionName, "R", roleId))
                return PermissionStatus.Allow;
        }
        return PermissionStatus.None;
    }
}

public sealed class ErpUserCompanyPermissionValueResolver(
    IErpPermissionScopeReader scopes,
    IPermissionStore store) : ErpScopedPermissionValueResolver("UC", scopes, store)
{
    protected override async Task<PermissionStatus> ResolveInScopeAsync(
        string permissionName, string userId, ErpPermissionScope scope)
        => await Store.IsAssignedAsync(permissionName, "UC",
            ErpPermissionKeys.UserCompany(userId, scope.CompanyId))
                ? PermissionStatus.Allow : PermissionStatus.None;
}

public sealed class ErpUserBranchPermissionValueResolver(
    IErpPermissionScopeReader scopes,
    IPermissionStore store) : ErpScopedPermissionValueResolver("UCB", scopes, store)
{
    protected override async Task<PermissionStatus> ResolveInScopeAsync(
        string permissionName, string userId, ErpPermissionScope scope)
    {
        if (scope.BranchId is not Guid branchId)
            return PermissionStatus.None;

        return await Store.IsAssignedAsync(permissionName, "UCB",
            ErpPermissionKeys.UserBranch(userId, scope.CompanyId, branchId))
                ? PermissionStatus.Allow : PermissionStatus.None;
    }
}

public static class ErpPermissionRegistration
{
    // Call after registering Ramsha Authorization/Permissions. This example intentionally owns
    // the entire resolver list; merge deliberately if the ERP has other custom providers.
    public static IServiceCollection AddErpPermissionResolvers<TScopeReader, TRoleReader>(
        this IServiceCollection services, bool enableGlobalUserGrants = false)
        where TScopeReader : class, IErpPermissionScopeReader
        where TRoleReader : class, IErpScopedRoleReader
    {
        services.AddScoped<IErpPermissionScopeReader, TScopeReader>();
        services.AddScoped<IErpScopedRoleReader, TRoleReader>();
        services.AddTransient<UserPermissionValueResolver>();
        services.AddTransient<ErpRolePermissionValueResolver>();
        services.AddTransient<ErpUserCompanyPermissionValueResolver>();
        services.AddTransient<ErpUserBranchPermissionValueResolver>();

        // PostConfigure replaces Ramsha's default U entry after normal module configuration,
        // avoiding duplicate R/U providers or an unintended unscoped role resolver.
        services.PostConfigure<RamshaPermissionOptions>(options =>
        {
            options.ValueResolvers.Clear();
            if (enableGlobalUserGrants)
                options.ValueResolvers.Add<UserPermissionValueResolver>();
            options.ValueResolvers.Add<ErpRolePermissionValueResolver>();
            options.ValueResolvers.Add<ErpUserCompanyPermissionValueResolver>();
            options.ValueResolvers.Add<ErpUserBranchPermissionValueResolver>();
        });
        return services;
    }
}
