using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ramsha.Settings;

/// <summary>
/// Extension methods for registering Ramsha settings services and dynamic option providers.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the in-memory definition store, resolvers, readers, and discovered definition/value providers.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddSettingsServices(this IServiceCollection services)
    {
        services.AddSingleton<InMemorySettingDefinitionStore>();
        services.TryAddTransient<ISettingDefinitionStore>(p => p.GetRequiredService<InMemorySettingDefinitionStore>());

        services.AddSingleton<NoneSettingStore>();
        services.TryAddTransient<ISettingStore>(p => p.GetRequiredService<NoneSettingStore>());

        services.TryAddTransient<ISettingOptionsService, SettingOptionsService>();
        services.AddTransient<ISettingResolver, SettingResolver>();
        services.TryAddTransient<ISettingDetailedResolver, SettingResolver>();
        services.TryAddTransient<IClientSettingsReader, ClientSettingsReader>();
        services.TryAddTransient<ISettingGroupReader, SettingGroupReader>();

        services.AddScoped<ISettingValueResolverManager, SettingValueResolverManager>();

        var settingValueResolverInterfaceType = typeof(ISettingValueResolver);
        var resolvers = RamshaTypeHelpers.GetImplementationTypes<SettingsModule>(settingValueResolverInterfaceType);
        foreach (var resolver in resolvers)
        {
            services.AddTransient(settingValueResolverInterfaceType, resolver);
            services.AddTransient(resolver);
        }

        var definitionProviderInterfaceType = typeof(ISettingDefinitionProvider);
        var definitionProviderTypes = RamshaTypeHelpers.GetImplementationTypes<SettingsModule>(definitionProviderInterfaceType);
        foreach (var provider in definitionProviderTypes)
        {
            services.AddTransient(provider);
            services.AddTransient(definitionProviderInterfaceType, provider);
        }

        services.Configure<RamshaSettingsOptions>(options =>
        {
            foreach (var provider in definitionProviderTypes)
            {
                if (!options.DefinitionProviders.Contains(provider))
                {
                    options.DefinitionProviders.Add(provider);
                }
            }

            options.ValueResolvers.Add<ConfigurationSettingValueResolver>();
            options.ValueResolvers.Add<MemorySettingValueResolver>();
        });

        return services;
    }

    /// <summary>
    /// Registers a scoped runtime/DB source; definitions reference its concrete type.
    /// </summary>
    /// <typeparam name="TProvider">The concrete <see cref="ISettingOptionsProvider"/> type.</typeparam>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddSettingOptionsProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, ISettingOptionsProvider
    {
        services.TryAddScoped<TProvider>();
        return services;
    }

    /// <summary>
    /// Maps a Contracts-owned source abstraction to its scoped implementation.
    /// </summary>
    /// <typeparam name="TSource">The abstraction interface referenced by setting definitions.</typeparam>
    /// <typeparam name="TProvider">The concrete scoped implementation.</typeparam>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddSettingOptionsProvider<TSource, TProvider>(this IServiceCollection services)
        where TSource : class, ISettingOptionsProvider
        where TProvider : class, TSource
    {
        services.TryAddScoped<TSource, TProvider>();
        return services;
    }
}
