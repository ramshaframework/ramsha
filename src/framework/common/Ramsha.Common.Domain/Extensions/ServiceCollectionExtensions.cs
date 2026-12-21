using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;
using Ramsha.Common.Domain;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for domain managers and shared domain infrastructure services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <typeparamref name="TManager"/> and its <typeparamref name="TManagerInterface"/> contract.</summary>
    public static void AddRamshaDomainManager<TManagerInterface, TManager>(this IServiceCollection services)
        where TManager : RamshaDomainManager, TManagerInterface
    {
        services.AddRamshaDomainManager(typeof(TManager), typeof(TManagerInterface));
    }

    /// <summary>Registers a concrete <typeparamref name="TManager"/> domain manager.</summary>
    public static void AddRamshaDomainManager<TManager>(this IServiceCollection services)
        where TManager : RamshaDomainManager
    {
        services.AddRamshaDomainManager(typeof(TManager));
    }

    /// <summary>Registers a domain manager type with property injection and optional interface alias.</summary>
    public static void AddRamshaDomainManager(this IServiceCollection services, Type managerType, Type? customManagerInterface = null)
    {
        if (!typeof(RamshaDomainManager).IsAssignableFrom(managerType))
        {
            throw new Exception("invalid ramsha service type");
        }

        services.TryAddTransient(managerType, provider => provider.CreateInstanceWithPropInjection(managerType));

        if (customManagerInterface is not null)
        {
            services.TryAddTransient(customManagerInterface, p => p.GetRequiredService(managerType));
        }
    }

    /// <summary>
    /// Registers default domain services (organization context, user/role finders, global query filter managers)
    /// and auto-registers all discovered <see cref="RamshaDomainManager"/> subclasses.
    /// </summary>
    public static IServiceCollection AddCommonDomainServices(this IServiceCollection services)
    {
        services.TryAddSingleton<ICurrentOrganization, CurrentOrganization>();
        services.TryAddTransient<IScopedRoleAssignmentReader, DefaultScopedRoleAssignmentReader>();
        services.TryAddTransient<IOrganizationScopeAccessValidator, DefaultOrganizationScopeAccessValidator>();
        services.TryAddTransient(typeof(IUserFinder<>), typeof(DefaultUserFinder<>));
        services.TryAddTransient(typeof(IRoleFinder<>), typeof(DefaultRoleFinder<>));
        services.TryAddTransient<IGlobalOrganizationAccessSeeder, NullGlobalOrganizationAccessSeeder>();
        services.TryAddSingleton<IPermissionRevisionInvalidator, NullPermissionRevisionInvalidator>();
        services.AddSingleton<IGlobalQueryFilterManager, GlobalQueryFilterManager>();
        services.AddSingleton(typeof(IGlobalQueryFilterManager<>), typeof(GlobalQueryFilterManager<>));

        var managerTypes = RamshaAssemblyHelpers.GetAssembliesWithAccessTo(typeof(CommonDomainModule))
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass &&
                        !t.IsAbstract &&
                        !t.IsGenericType &&
                        typeof(RamshaDomainManager).IsAssignableFrom(t))
            .ToList();

        foreach (var type in managerTypes)
        {
            services.AddRamshaDomainManager(type);
        }

        return services;
    }
}
