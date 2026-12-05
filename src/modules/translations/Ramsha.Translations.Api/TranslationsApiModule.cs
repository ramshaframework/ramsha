using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;
using Ramsha.Localization;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ramsha.Translations.Api;

public class TranslationsApiModule : RamshaModule
{
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddAuthorization(TranslationsAuthorizationPolicies.Configure);
        context.Services.Configure<RamshaApplicationConfigurationOptions>(options => options.Enabled = true);
        context.Services.Configure<RamshaLocalizationEndpointOptions>(options => options.Enabled = true);
        context.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<RamshaLocalizationEndpointOptions>, TranslationsReadDefaults>());
    }

    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        // The module owns discovery, including hosts using AddControllersAsServices.
        context.PrepareOptions<IMvcBuilder>(builder =>
            builder.AddApplicationPart(typeof(TranslationsController).Assembly));
    }

    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
        .DependsOn<TranslationsContractsModule>()
        .DependsOn<AspNetCoreMvcModule>();
    }
}

/// <summary>Database module defaults; plain MVC/JSON-only hosts retain explicit opt-in.</summary>
internal sealed class TranslationsReadDefaults(IOptions<RamshaLocalizationOptions> localization)
    : IPostConfigureOptions<RamshaLocalizationEndpointOptions>
{
    public void PostConfigure(string? name, RamshaLocalizationEndpointOptions options)
    {
        if (name != Options.DefaultName || options.Resources.Count != 0) return;
        // An explicit map replaces discovery. Auto-discovered resources require
        // authentication, even when the configuration document is public.
        foreach (var resource in localization.Value.Resources.Keys)
            options.Resources[resource] = new();
    }
}
