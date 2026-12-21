using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;

namespace Ramsha.Translations.Api;

/// <summary>
/// API module registering language and translation management controllers.
/// </summary>
public class TranslationsApiModule : RamshaModule
{
    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddAuthorization();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        // The module owns discovery, including hosts using AddControllersAsServices.
        context.PrepareOptions<IMvcBuilder>(builder =>
            builder.AddApplicationPart(typeof(TranslationsController).Assembly));
    }

    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<TranslationsContractsModule>()
            .DependsOn<AspNetCoreMvcModule>();
    }
}
