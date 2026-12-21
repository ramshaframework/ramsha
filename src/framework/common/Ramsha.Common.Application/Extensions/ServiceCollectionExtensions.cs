using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;
using Ramsha.Common.Application;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering Ramsha application services with property injection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <typeparamref name="TService"/> and its <typeparamref name="TServiceInterface"/> contract as transient.</summary>
    public static void AddRamshaService<TServiceInterface, TService>(this IServiceCollection services)
        where TService : RamshaService, TServiceInterface
    {
        services.AddRamshaService(typeof(TService), typeof(TServiceInterface));
    }

    /// <summary>Registers <typeparamref name="TService"/> as a transient Ramsha application service.</summary>
    public static void AddRamshaService<TService>(this IServiceCollection services)
        where TService : RamshaService
    {
        services.AddRamshaService(typeof(TService));
    }

    /// <summary>
    /// Registers a concrete <see cref="RamshaService"/> type and optionally an interface contract as transient.
    /// </summary>
    public static void AddRamshaService(this IServiceCollection services, Type serviceType, Type? customServiceInterface = null)
    {
        if (!typeof(RamshaService).IsAssignableFrom(serviceType))
        {
            throw new Exception("invalid ramsha service type");
        }

        services.TryAddTransient(serviceType, provider => provider.CreateInstanceWithPropInjection(serviceType));
        if (customServiceInterface is not null)
        {
            services.TryAddTransient(customServiceInterface, p => p.GetRequiredService(serviceType));
        }
    }

    /// <summary>Registers a concrete <see cref="RamshaService"/> type as transient.</summary>
    public static void AddRamshaService(this IServiceCollection services, Type serviceType)
    {
        if (!typeof(RamshaService).IsAssignableFrom(serviceType))
        {
            throw new Exception("invalid ramsha service type");
        }

        services.AddTransient(serviceType, provider => provider.CreateInstanceWithPropInjection(serviceType));
    }

    /// <summary>
    /// Discovers and registers all non-abstract, non-generic <see cref="RamshaService"/> types
    /// across assemblies referencing <see cref="CommonApplicationModule"/>.
    /// </summary>
    public static IServiceCollection AddCommonApplicationServices(this IServiceCollection services)
    {
        var appServiceTypes = RamshaAssemblyHelpers.GetAssembliesWithAccessTo(typeof(CommonApplicationModule))
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass &&
                        !t.IsAbstract &&
                        !t.IsGenericType &&
                        typeof(RamshaService).IsAssignableFrom(t))
            .ToList();

        foreach (var type in appServiceTypes)
        {
            services.AddRamshaService(type);
        }

        return services;
    }
}
