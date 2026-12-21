using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Ramsha.AspNetCore.Security.Claims;
using Ramsha.Localization;
using Ramsha.Security.Claims;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Service registration helpers for the MVC client configuration and localization endpoints.
/// </summary>
public static class ClientConfigurationServiceCollectionExtensions
{
    /// <summary>
    /// Service registration for MVC client configuration; normally called by AspNetCoreMvcModule.
    /// </summary>
    public static IServiceCollection AddRamshaClientConfigurationServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddSingleton<IPrincipalAccessor, HttpPrincipalAccessor>();
        services.TryAddTransient<IApplicationConfigurationService, ApplicationConfigurationService>();
        services.TryAddTransient<IApplicationLocalizationService, ApplicationLocalizationService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<RamshaLocalizationEndpointOptions>, LocalizationReadDefaults>());
        return services;
    }
}

internal sealed class LocalizationReadDefaults(IOptions<RamshaLocalizationOptions> localization)
    : IPostConfigureOptions<RamshaLocalizationEndpointOptions>
{
    public void PostConfigure(string? name, RamshaLocalizationEndpointOptions options)
    {
        if (name != Options.DefaultName || options.Resources.Count != 0)
        {
            return;
        }

        // Only the owning module can classify a registered resource for client
        // delivery. Endpoint options may restrict that set, never opt in private resources.
        foreach (var resource in localization.Value.Resources.Values.Where(r => r.IsClient))
        {
            options.Resources[resource.Name] = new();
        }
    }
}
