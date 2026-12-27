using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Ramsha;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Core <see cref="IServiceCollection"/> and <see cref="IServiceProvider"/> extensions for bootstrapping Ramsha.
/// </summary>
public static class ServiceCollectionExtensions
{
    private static readonly object RamshaRegistrationLock = new();

    private static RamshaAsServiceEngine GetOrCreateRamshaEngine(IServiceCollection services)
    {
        lock (RamshaRegistrationLock)
        {
            return services.GetSingletonInstanceOrNull<RamshaAsServiceEngine>()
                ?? new RamshaAsServiceEngine(services, []);
        }
    }

    /// <summary>Synchronously configures Ramsha modules as a service inside an existing host.</summary>
    public static IExternalRamshaEngine AddRamsha(this IServiceCollection services, Action<RamshaBuilder> action)
    {
        var builder = new RamshaBuilder();
        action(builder);

        var engine = GetOrCreateRamshaEngine(services);

        Task.Run(() => engine.ConfigureRegistrationAsync(builder.Modules, builder.PrepareActions))
            .GetAwaiter().GetResult();

        return engine;
    }

    /// <summary>Asynchronously configures Ramsha modules as a service inside an existing host.</summary>
    public static async Task<IExternalRamshaEngine> AddRamshaAsync(this IServiceCollection services, Action<RamshaBuilder> action)
    {
        var builder = new RamshaBuilder();
        action(builder);

        var engine = GetOrCreateRamshaEngine(services);

        await engine.ConfigureRegistrationAsync(builder.Modules, builder.PrepareActions);

        return engine;
    }

    /// <summary>Builds a <see cref="RamshaServiceProvider"/> over <paramref name="services"/>.</summary>
    public static IServiceProvider BuildRamshaServiceProvider(
        this IServiceCollection services,
        ServiceProviderOptions? options = null,
        IServiceProviderResolver? resolver = null)
    {
        ArgumentNullException.ThrowIfNull(services, nameof(services));
        return new RamshaServiceProvider(services, options, resolver);
    }

    /// <summary>Registers and configures an external Ramsha application rooted at <typeparamref name="TStartupModule"/>.</summary>
    public static IExternalRamshaAppEngine AddRamshaApp<TStartupModule>(
        [NotNull] this IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
        where TStartupModule : IRamshaModule
    {
        return RamshaFactory.CreateApp<TStartupModule>(services, optionsAction);
    }

    /// <summary>Registers and configures an external Ramsha application rooted at <paramref name="startupModuleType"/>.</summary>
    public static IExternalRamshaAppEngine AddRamshaApp(
        [NotNull] this IServiceCollection services,
        [NotNull] Type startupModuleType,
        Action<AppCreationOptions>? optionsAction = null)
    {
        return RamshaFactory.CreateApp(startupModuleType, services, optionsAction);
    }

    /// <summary>Asynchronously registers and configures an external Ramsha application rooted at <typeparamref name="TStartupModule"/>.</summary>
    public static async Task<IExternalRamshaAppEngine> AddRamshaAppAsync<TStartupModule>(
        [NotNull] this IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
        where TStartupModule : IRamshaModule
    {
        return await RamshaFactory.CreateAppAsync<TStartupModule>(services, optionsAction);
    }

    /// <summary>Asynchronously registers and configures an external Ramsha application rooted at <paramref name="startupModuleType"/>.</summary>
    public static async Task<IExternalRamshaAppEngine> AddRamshaAppAsync(
        [NotNull] this IServiceCollection services,
        [NotNull] Type startupModuleType,
        Action<AppCreationOptions>? optionsAction = null)
    {
        return await RamshaFactory.CreateAppAsync(startupModuleType, services, optionsAction);
    }

    /// <summary>Gets the registered application name.</summary>
    public static string? GetApplicationName(this IServiceCollection services)
    {
        return services.GetSingletonInstance<IAppInfoAccessor>().ApplicationName;
    }

    /// <summary>Gets the registered application instance identifier.</summary>
    public static string GetApplicationInstanceId(this IServiceCollection services)
    {
        return services.GetSingletonInstance<IAppInfoAccessor>().InstanceId;
    }

    /// <summary>Gets the registered <see cref="IRamshaHostEnvironment"/> singleton.</summary>
    public static IRamshaHostEnvironment GetRamshaHostEnvironment(this IServiceCollection services)
    {
        return services.GetSingletonInstance<IRamshaHostEnvironment>();
    }

    /// <summary>Returns the implementation type for both keyed and unkeyed service descriptors.</summary>
    public static Type? NormalizedImplementationType(this ServiceDescriptor descriptor)
    {
        return descriptor.IsKeyedService ? descriptor.KeyedImplementationType : descriptor.ImplementationType;
    }

    /// <summary>Returns the implementation instance for both keyed and unkeyed service descriptors.</summary>
    public static object? NormalizedImplementationInstance(this ServiceDescriptor descriptor)
    {
        return descriptor.IsKeyedService ? descriptor.KeyedImplementationInstance : descriptor.ImplementationInstance;
    }

    /// <summary>Returns <see langword="true"/> if <typeparamref name="T"/> is registered in <paramref name="services"/>.</summary>
    public static bool IsAdded<T>(this IServiceCollection services)
    {
        return services.IsAdded(typeof(T));
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="type"/> is registered in <paramref name="services"/>.</summary>
    public static bool IsAdded(this IServiceCollection services, Type type)
    {
        return services.Any(d => d.ServiceType == type);
    }

    /// <summary>Gets an already-instantiated singleton instance of <typeparamref name="T"/> or <see langword="null"/>.</summary>
    public static T? GetSingletonInstanceOrNull<T>(this IServiceCollection services)
    {
        return (T?)services
            .FirstOrDefault(d => d.ServiceType == typeof(T))
            ?.NormalizedImplementationInstance();
    }

    /// <summary>Gets an already-instantiated singleton instance of <typeparamref name="T"/>, throwing if absent.</summary>
    public static T GetSingletonInstance<T>(this IServiceCollection services)
    {
        var service = services.GetSingletonInstanceOrNull<T>();
        if (service == null)
        {
            throw new InvalidOperationException("Could not find singleton service: " + typeof(T).AssemblyQualifiedName);
        }

        return service;
    }

    /// <summary>Builds a service provider via a registered <see cref="IServiceProviderFactory{TContainerBuilder}"/> if present, else the default provider.</summary>
    public static IServiceProvider BuildServiceProviderFromFactory([NotNull] this IServiceCollection services)
    {
        foreach (var service in services)
        {
            var factoryInterface = service.NormalizedImplementationInstance()?.GetType()
                .GetTypeInfo()
                .GetInterfaces()
                .FirstOrDefault(i => i.GetTypeInfo().IsGenericType &&
                                     i.GetGenericTypeDefinition() == typeof(IServiceProviderFactory<>));

            if (factoryInterface == null)
            {
                continue;
            }

            var containerBuilderType = factoryInterface.GenericTypeArguments[0];
            return (IServiceProvider)typeof(ServiceCollectionExtensions)
                .GetTypeInfo()
                .GetMethods()
                .Single(m => m.Name == nameof(BuildServiceProviderFromFactory) && m.IsGenericMethod)
                .MakeGenericMethod(containerBuilderType)
                .Invoke(null, new object?[] { services, null })!;
        }

        return services.BuildServiceProvider();
    }

    /// <summary>Populates public properties decorated with <see cref="InjectableAttribute"/> on <paramref name="service"/>.</summary>
    public static void InjectProperties(this IServiceProvider provider, Type type, object service)
    {
        if (service is null)
        {
            return;
        }

        var propInfos = service.GetType()
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.GetCustomAttribute<InjectableAttribute>() != null)
            .ToList();

        foreach (var propInfo in propInfos)
        {
            var instance = provider.GetService(propInfo.PropertyType);
            propInfo.SetValue(service, instance);
        }
    }

    /// <summary>Builds a service provider via the registered <see cref="IServiceProviderFactory{TContainerBuilder}"/>.</summary>
    public static IServiceProvider BuildServiceProviderFromFactory<TContainerBuilder>(
        [NotNull] this IServiceCollection services,
        Action<TContainerBuilder>? builderAction = null) where TContainerBuilder : notnull
    {
        var serviceProviderFactory = services.GetSingletonInstanceOrNull<IServiceProviderFactory<TContainerBuilder>>();
        if (serviceProviderFactory == null)
        {
            throw new Exception($"Could not find {typeof(IServiceProviderFactory<TContainerBuilder>).FullName} in {services}.");
        }

        var builder = serviceProviderFactory.CreateBuilder(services);
        builderAction?.Invoke(builder);
        return serviceProviderFactory.CreateServiceProvider(builder);
    }

    internal static T? GetService<T>(this IServiceCollection services)
    {
        return services
            .GetSingletonInstance<IRamshaEngine>()
            .ServiceProvider
            .GetService<T>();
    }

    internal static object? GetService(this IServiceCollection services, Type type)
    {
        return services
            .GetSingletonInstance<IRamshaEngine>()
            .ServiceProvider
            .GetService(type);
    }

    /// <summary>Resolves a required service from the registered <see cref="IRamshaEngine.ServiceProvider"/>.</summary>
    public static T GetRequiredService<T>(this IServiceCollection services) where T : notnull
    {
        return services
            .GetSingletonInstance<IRamshaEngine>()
            .ServiceProvider
            .GetRequiredService<T>();
    }

    /// <summary>Resolves a required service from the registered <see cref="IRamshaEngine.ServiceProvider"/>.</summary>
    public static object GetRequiredService(this IServiceCollection services, Type type)
    {
        return services
            .GetSingletonInstance<IRamshaEngine>()
            .ServiceProvider
            .GetRequiredService(type);
    }

    /// <summary>Returns a thread-safe lazy resolver for an optional service.</summary>
    public static Lazy<T?> GetServiceLazy<T>(this IServiceCollection services)
    {
        return new Lazy<T?>(services.GetService<T>, true);
    }

    /// <summary>Returns a thread-safe lazy resolver for an optional service.</summary>
    public static Lazy<object?> GetServiceLazy(this IServiceCollection services, Type type)
    {
        return new Lazy<object?>(() => services.GetService(type), true);
    }

    /// <summary>Returns a thread-safe lazy resolver for a required service.</summary>
    public static Lazy<T> GetRequiredServiceLazy<T>(this IServiceCollection services) where T : notnull
    {
        return new Lazy<T>(services.GetRequiredService<T>, true);
    }

    /// <summary>Returns a thread-safe lazy resolver for a required service.</summary>
    public static Lazy<object> GetRequiredServiceLazy(this IServiceCollection services, Type type)
    {
        return new Lazy<object>(() => services.GetRequiredService(type), true);
    }

    /// <summary>Gets the root <see cref="IServiceProvider"/> stored via <see cref="IObjectAccessor{T}"/>, if set.</summary>
    public static IServiceProvider? GetServiceProviderOrNull(this IServiceCollection services)
    {
        return services.GetObjectOrNull<IServiceProvider>();
    }

    /// <summary>Gets an already-instantiated singleton instance of <typeparamref name="T"/> or <see langword="null"/>.</summary>
    public static T? GetSingletonOrNull<T>(this IServiceCollection services)
    {
        return (T?)services.FirstOrDefault(d => d.ServiceType == typeof(T))
            ?.NormalizedImplementationInstance();
    }

    /// <summary>Replaces the registered <see cref="IConfiguration"/> singleton.</summary>
    public static IServiceCollection ReplaceConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        return services.Replace(ServiceDescriptor.Singleton<IConfiguration>(configuration));
    }

    /// <summary>Gets the registered <see cref="IConfiguration"/> instance, throwing if absent.</summary>
    public static IConfiguration GetConfiguration(this IServiceCollection services)
    {
        return services.GetConfigurationOrNull() ??
               throw new Exception("Could not find an implementation of " + typeof(IConfiguration).AssemblyQualifiedName + " in the service collection.");
    }

    /// <summary>Gets the registered <see cref="IConfiguration"/> instance from <see cref="HostBuilderContext"/> or DI, or <see langword="null"/>.</summary>
    public static IConfiguration? GetConfigurationOrNull(this IServiceCollection services)
    {
        var hostBuilderContext = services.GetSingletonInstanceOrNull<HostBuilderContext>();
        if (hostBuilderContext?.Configuration != null)
        {
            return hostBuilderContext.Configuration as IConfigurationRoot;
        }

        return services.GetSingletonInstanceOrNull<IConfiguration>();
    }
}
