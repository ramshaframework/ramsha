using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration extensions for permissions application services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers permission evaluation, management, auditing, revision tracking, and seeding services.
    /// </summary>
    public static IServiceCollection AddPermissionsApplicationServices(this IServiceCollection services)
    {
        services.AddRamshaService<IPermissionsService, PermissionsService>();
        services.AddAuthorizationCore();
        services.TryAddScoped<ScopedPermissionEvaluationCache>();
        services.TryAddScoped<IScopedPermissionEvaluation>(sp => sp.GetRequiredService<ScopedPermissionEvaluationCache>());
        services.AddScoped<IPermissionEvaluationCacheInvalidator>(sp => sp.GetRequiredService<ScopedPermissionEvaluationCache>());
        services.AddSingleton<PermissionRevisionStore>();
        services.Replace(ServiceDescriptor.Singleton<IPermissionRevisionInvalidator>(sp => sp.GetRequiredService<PermissionRevisionStore>()));
        services.AddSingleton<IPermissionRevisionReader>(sp => sp.GetRequiredService<PermissionRevisionStore>());
        services.AddScoped<RequestScopedPermissionStore>();
        services.Replace(ServiceDescriptor.Scoped<IPermissionStore>(sp => sp.GetRequiredService<RequestScopedPermissionStore>()));
        services.AddScoped<IPermissionBatchPreloader>(sp => sp.GetRequiredService<RequestScopedPermissionStore>());
        services.AddScoped<PermissionManagementAuthorizer>();
        services.TryAddScoped<IPermissionManagementAccess>(sp => sp.GetRequiredService<PermissionManagementAuthorizer>());
        services.Replace(ServiceDescriptor.Scoped<IPermissionManagementAuthorizer>(sp => sp.GetRequiredService<PermissionManagementAuthorizer>()));
        services.AddScoped<IScopedRoleAssignmentAuthorizer>(sp => sp.GetRequiredService<PermissionManagementAuthorizer>());
        services.AddScoped<IPermissionAuditWriter, PermissionAuditWriter>();
        services.AddScoped<IPermissionAuditQueryService, PermissionAuditQueryService>();
        services.AddScoped<IPermissionGrantChangeHandler, PermissionGrantChangeHandler>();
        services.AddScoped<IDefaultAdminPermissionSeeder, DefaultAdminPermissionSeeder>();
        services.TryAddScoped<IEffectivePermissionsService, EffectivePermissionsService>();
        services.TryAddScoped<IPermissionTargetResolverService, PermissionTargetResolverService>();
        services.Replace(ServiceDescriptor.Transient<IPermissionsService, AuditedPermissionsService>());
        return services;
    }
}
