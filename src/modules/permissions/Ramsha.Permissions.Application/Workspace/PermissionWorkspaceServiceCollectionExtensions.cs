using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Localization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
namespace Ramsha.Permissions.Application;
public static class PermissionWorkspaceServiceCollectionExtensions
{
    public static IServiceCollection AddPermissionWorkspaceServices(this IServiceCollection services)
    {
        services.Configure<PermissionWorkspaceOptions>(o => o.Enabled = true);
        services.Configure<RamshaLocalizationOptions>(o =>
        {
            if (!o.Resources.ContainsKey("PermissionsUi")) o.Resources.Add<PermissionWorkspaceResource>()
                .SetEmbeddedJson<PermissionWorkspaceResource>("Ramsha.Permissions.Contracts.Resources.PermissionsUi").ExposeToClient();
        });
        services.AddTransient<PermissionWorkspaceDefinitionProvider>();
        services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<PermissionWorkspaceDefinitionProvider>());
        services.TryAddTransient<IPermissionIdentityDirectory, DefaultPermissionIdentityDirectory>();
        services.TryAddTransient<IPermissionRoleAssignments, DefaultPermissionRoleAssignments>();
        services.TryAddScoped<ScopedPermissionEvaluationCache>();
        services.AddScoped<IPermissionEvaluationCacheInvalidator>(sp => sp.GetRequiredService<ScopedPermissionEvaluationCache>());
        services.AddSingleton<PermissionRevisionStore>();
        services.Replace(ServiceDescriptor.Singleton<IPermissionRevisionInvalidator>(sp => sp.GetRequiredService<PermissionRevisionStore>()));
        services.AddSingleton<IPermissionRevisionReader>(sp => sp.GetRequiredService<PermissionRevisionStore>());
        services.AddScoped<RequestScopedPermissionStore>();
        services.Replace(ServiceDescriptor.Scoped<IPermissionStore>(sp => sp.GetRequiredService<RequestScopedPermissionStore>()));
        services.AddScoped<IPermissionBatchPreloader>(sp => sp.GetRequiredService<RequestScopedPermissionStore>());
        services.AddScoped<WorkspacePermissionManagementAuthorizer>();
        services.Replace(ServiceDescriptor.Scoped<IPermissionManagementAuthorizer>(sp => sp.GetRequiredService<WorkspacePermissionManagementAuthorizer>()));
        services.AddScoped<IScopedRoleAssignmentAuthorizer>(sp => sp.GetRequiredService<WorkspacePermissionManagementAuthorizer>());
        services.AddScoped<IPermissionAuditWriter, PermissionAuditWriter>();
        services.AddScoped<IPermissionAuditQueryService, PermissionAuditQueryService>();
        services.AddScoped<IPermissionGrantChangeHandler, PermissionGrantChangeHandler>();
        services.AddScoped<IRolePermissionGrantMaintenance, RolePermissionGrantMaintenance>();
        services.AddScoped<IDefaultAdminPermissionSeeder, DefaultAdminPermissionSeeder>();
        services.AddScoped<IEffectivePermissionsService, EffectivePermissionsService>();
        services.AddScoped<IPermissionTargetResolverService, PermissionTargetResolverService>();
        services.Replace(ServiceDescriptor.Transient<IPermissionsService, AuditedPermissionsService>());
        return services;
    }
}
