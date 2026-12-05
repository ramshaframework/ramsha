using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;

namespace Ramsha.Translations.Api;

public class TranslationsApiModule : RamshaModule
{
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddAuthorization(TranslationsAuthorizationPolicies.Configure);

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
