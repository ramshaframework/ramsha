using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;

namespace Microsoft.Extensions.DependencyInjection;

internal static class InternalServiceCollectionExtensions
{
    private static void AddMicrosoftCoreServices(IServiceCollection services)
    {
        services.AddOptions();
        services.AddLogging();
        services.AddRamshaResultLocalization();
    }

    internal static void AddRamshaHooks(this IServiceCollection services)
    {
        var initHookInterfaceType = typeof(IInitHookContributor);
        var initHooks = RamshaTypeHelpers.GetRamshaTypes(initHookInterfaceType);
        foreach (var hook in initHooks)
        {
            services.TryAddEnumerable(ServiceDescriptor.Transient(initHookInterfaceType, hook));
            services.TryAdd(ServiceDescriptor.Transient(hook, hook));
        }

        var shutdownHookInterfaceType = typeof(IShutdownHookContributor);
        var shutdownHooks = RamshaTypeHelpers.GetImplementationTypes<RamshaModule>(shutdownHookInterfaceType);
        foreach (var hook in shutdownHooks)
        {
            services.TryAddEnumerable(ServiceDescriptor.Transient(shutdownHookInterfaceType, hook));
            services.TryAdd(ServiceDescriptor.Transient(hook, hook));
        }
    }

    internal static void AddRamshaCoreServices(this IServiceCollection services)
    {
        AddMicrosoftCoreServices(services);
        services.TryAddSingleton<IBootstrapLoggerFactory>(new DefaultBootstrapLoggerFactory());
        services.AddScoped<IRamshaHooksManager, RamshaHooksManager>();

        services.PrepareOptions<RamshaTypeReplacementOptions>(options => { });
    }
}
