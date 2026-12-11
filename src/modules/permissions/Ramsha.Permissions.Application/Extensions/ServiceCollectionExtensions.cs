using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Localization;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPermissionsApplicationServices(this IServiceCollection services)
    {
        services.AddRamshaService<IPermissionsService, PermissionsService>();
        services.AddAuthorizationCore(PermissionManagementPolicies.Configure);
        services.Configure<PermissionWorkspaceOptions>(o => o.Enabled = true);
        services.Configure<RamshaLocalizationOptions>(o =>
        {
            if (!o.Resources.ContainsKey("PermissionsUi")) o.Resources.Add<PermissionWorkspaceResource>()
                .SetEmbeddedJson<PermissionWorkspaceResource>("Ramsha.Permissions.Contracts.Resources.PermissionsUi").ExposeToClient();
        });
        services.AddTransient<PermissionWorkspaceDefinitionProvider>();
        services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<PermissionWorkspaceDefinitionProvider>());
        services.TryAddScoped<ScopedPermissionEvaluationCache>();
        services.TryAddScoped<IScopedPermissionEvaluation>(sp => sp.GetRequiredService<ScopedPermissionEvaluationCache>());
        services.AddScoped<IPermissionEvaluationCacheInvalidator>(sp => sp.GetRequiredService<ScopedPermissionEvaluationCache>());
        services.AddSingleton<PermissionRevisionStore>();
        services.Replace(ServiceDescriptor.Singleton<IPermissionRevisionInvalidator>(sp => sp.GetRequiredService<PermissionRevisionStore>()));
        services.AddSingleton<IPermissionRevisionReader>(sp => sp.GetRequiredService<PermissionRevisionStore>());
        services.AddScoped<RequestScopedPermissionStore>();
        services.Replace(ServiceDescriptor.Scoped<IPermissionStore>(sp => sp.GetRequiredService<RequestScopedPermissionStore>()));
        services.AddScoped<IPermissionBatchPreloader>(sp => sp.GetRequiredService<RequestScopedPermissionStore>());
        services.AddScoped<WorkspacePermissionManagementAuthorizer>();
        services.TryAddScoped<IPermissionWorkspaceAccess>(sp => sp.GetRequiredService<WorkspacePermissionManagementAuthorizer>());
        services.Replace(ServiceDescriptor.Scoped<IPermissionManagementAuthorizer>(sp => sp.GetRequiredService<WorkspacePermissionManagementAuthorizer>()));
        services.AddScoped<IScopedRoleAssignmentAuthorizer>(sp => sp.GetRequiredService<WorkspacePermissionManagementAuthorizer>());
        services.AddScoped<IPermissionAuditWriter, PermissionAuditWriter>();
        services.AddScoped<IPermissionAuditQueryService, PermissionAuditQueryService>();
        services.AddScoped<IPermissionGrantChangeHandler, PermissionGrantChangeHandler>();
        services.AddScoped<IDefaultAdminPermissionSeeder, DefaultAdminPermissionSeeder>();
        services.AddScoped<IEffectivePermissionsService, EffectivePermissionsService>();
        services.AddScoped<IPermissionTargetResolverService, PermissionTargetResolverService>();
        services.Replace(ServiceDescriptor.Transient<IPermissionsService, AuditedPermissionsService>());
        return services;
    }
}
