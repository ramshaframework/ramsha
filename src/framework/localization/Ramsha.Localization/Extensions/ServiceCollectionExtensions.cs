
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Ramsha;
using Ramsha.Localization;

namespace Microsoft.Extensions.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRamshaLocalizationServices(this IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IStringLocalizerFactory, RamshaStringLocalizerFactory>());
        services.AddTransient(typeof(IStringLocalizer<>), typeof(RamshaStringLocalizer<>));

        var resourcesStoreInterfaceType = typeof(ILocalizationResourceStore);

        var stores = RamshaTypeHelpers.GetImplementationTypes<LocalizationModule>(resourcesStoreInterfaceType);
        foreach (var store in stores)
        {
            if (store == typeof(JsonLocalizationResourcesStore))
            {
                services.AddSingleton<JsonLocalizationResourcesStore>();
                services.AddSingleton<ILocalizationResourceStore>(
                    sp => sp.GetRequiredService<JsonLocalizationResourcesStore>()
                );
                continue;
            }
            services.AddTransient(resourcesStoreInterfaceType, store);
            services.AddTransient(store);
        }

        services.Configure<RamshaLocalizationOptions>(options =>
        {
            options.ResourcesStores.Add<JsonLocalizationResourcesStore>();
            if (!options.Resources.ContainsKey("Ramsha"))
                options.Resources.Add<RamshaResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaResource>("Ramsha.Localization.Resources.Ramsha");
        });

        services.Configure<RamshaErrorLocalizationOptions>(options =>
        {
            options.ResourceType ??= typeof(RamshaResource);
        });

        services.AddSingleton<IRamshaResourcesLoader, RamshaResourcesLoader>();
        services.TryAddTransient<IRamshaLocalizationReader, RamshaLocalizationReader>();
        services.AddTransient<ILocalizationLanguagesProvider, ConfigurationLocalizationLanguagesProvider>();
        services.AddTransient<IResourcesDefinitionsProvider, ConfigurationLocalizationResourcesProvider>();

        return services;
    }
}
