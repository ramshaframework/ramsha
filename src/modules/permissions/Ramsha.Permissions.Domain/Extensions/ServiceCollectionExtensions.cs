using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Domain.Services;
using Ramsha.Permissions.Shared;
using Ramsha.Settings;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration extensions for permissions domain services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers permission managers, policy accessor/guards, validators, and the default persistent permission store.
    /// </summary>
    public static IServiceCollection AddPermissionsDomainServices(this IServiceCollection services)
    {
        services.TryAddScoped<IPermissionPolicyAccessor, PermissionPolicyAccessor>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISettingMutationGuard, PermissionPolicyMutationGuard>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISettingChangeObserver, PermissionPolicyChangeObserver>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISettingValueValidator, PermissionPolicySettingValidator>());
        services.AddRamshaDomainManager<IPermissionManager, PermissionManager>();
        services.Replace(ServiceDescriptor.Transient(typeof(IPermissionStore), typeof(PersistPermissionStore)));
        return services;
    }
}
