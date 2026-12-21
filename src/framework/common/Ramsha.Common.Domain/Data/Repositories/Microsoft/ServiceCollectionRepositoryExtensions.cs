using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Domain;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for default and custom Ramsha repositories.
/// </summary>
public static class ServiceCollectionRepositoryExtensions
{
    /// <summary>Registers a concrete custom repository type as transient.</summary>
    public static IServiceCollection RegisterCustomRepository(
        this IServiceCollection services,
        Type repositoryType)
    {
        services.AddTransient(repositoryType);
        return services;
    }

    /// <summary>Registers a custom repository implementation against its interface with property injection.</summary>
    public static IServiceCollection RegisterCustomRepository(
        this IServiceCollection services,
        Type repositoryInterface,
        Type repositoryImplementation)
    {
        services.AddTransient(repositoryInterface, p => p.CreateInstanceWithPropInjection(repositoryImplementation));
        return services;
    }

    /// <summary>Registers default <see cref="IRepository{TEntity}"/> (and keyed overload) mappings for <paramref name="entityType"/>.</summary>
    public static IServiceCollection RegisterDefaultRepository(
        this IServiceCollection services,
        Type entityType,
        Type repositoryImplementationType,
        bool replaceExisting = false)
    {
        var repositoryInterface = typeof(IRepository<>).MakeGenericType(entityType);
        if (repositoryInterface.IsAssignableFrom(repositoryImplementationType))
        {
            RegisterRepository(services, repositoryInterface, repositoryImplementationType, replaceExisting);
        }

        var primaryKeyType = EntityHelper.FindPrimaryKeyType(entityType);
        if (primaryKeyType != null)
        {
            var repositoryInterfaceWithPk = typeof(IRepository<,>).MakeGenericType(entityType, primaryKeyType);
            if (repositoryInterfaceWithPk.IsAssignableFrom(repositoryImplementationType))
            {
                RegisterRepository(services, repositoryInterfaceWithPk, repositoryImplementationType, replaceExisting);
            }
        }

        return services;
    }

    private static void RegisterRepository(
        IServiceCollection services,
        Type serviceType,
        Type implementationType,
        bool replaceExisting)
    {
        var descriptor = ServiceDescriptor.Transient(serviceType, p => p.CreateInstanceWithPropInjection(implementationType));

        if (replaceExisting)
        {
            services.Replace(descriptor);
        }
        else
        {
            services.TryAdd(descriptor);
        }
    }
}
