using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ramsha.Authorization;

/// <summary>
/// Extension methods for registering Ramsha permission authorization services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers permission definition stores, checker, policy provider, authorization handler,
    /// and discovered value resolvers and definition providers.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddAuthorizationServices(this IServiceCollection services)
    {
        services.AddTransient<IPermissionDefinitionManager, PermissionDefinitionManager>();

        // Register definition stores.
        services.AddSingleton<InMemoryPermissionDefinitionStore>();
        services.AddTransient<IPermissionDefinitionStore>(p => p.GetRequiredService<InMemoryPermissionDefinitionStore>());

        services.AddSingleton<IPermissionDefinitionContext, PermissionDefinitionContext>();

        services.AddSingleton<InMemoryPermissionStore>();
        services.TryAddTransient<IPermissionStore>(p => p.GetRequiredService<InMemoryPermissionStore>());

        services.AddScoped<IPermissionChecker, PermissionChecker>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<IAuthorizationPolicyProvider, RamshaAuthorizationPolicyProvider>();

        services.AddScoped<PermissionProviderResolversManager>();
        services.TryAddScoped<IRolePermissionKeyProvider, ClaimsRolePermissionKeyProvider>();

        var permissionResolverInterfaceType = typeof(IPermissionValueResolver);
        var permissionResolvers = RamshaTypeHelpers.GetImplementationTypes<AuthorizationModule>(permissionResolverInterfaceType);
        foreach (var resolver in permissionResolvers)
        {
            services.TryAddEnumerable(ServiceDescriptor.Transient(permissionResolverInterfaceType, resolver));
            services.TryAdd(ServiceDescriptor.Transient(resolver, resolver));
        }

        var definitionProviderInterfaceType = typeof(IPermissionDefinitionProvider);
        var definitionProviderTypes = RamshaTypeHelpers.GetImplementationTypes<AuthorizationModule>(definitionProviderInterfaceType);
        foreach (var provider in definitionProviderTypes)
        {
            services.TryAdd(ServiceDescriptor.Transient(provider, provider));
            services.TryAddEnumerable(ServiceDescriptor.Transient(definitionProviderInterfaceType, provider));
        }

        return services;
    }
}
