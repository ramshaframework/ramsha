using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Ramsha.AspNetCore.Security.Claims;
using Ramsha.Localization;
using Ramsha.Security.Claims;

namespace Ramsha.AspNetCore.Mvc;

public static class ClientConfigurationServiceCollectionExtensions
{
    /// <summary>Service registration for MVC client configuration; normally called by AspNetCoreMvcModule.</summary>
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
        if (name != Options.DefaultName || options.Resources.Count != 0) return;
        // Registered UI resources are public by default, including pre-login reads. A nonempty explicit
        // map replaces automatic discovery, including its per-resource policies.
        foreach (var resource in localization.Value.Resources.Keys)
            options.Resources[resource] = new();
    }
}
