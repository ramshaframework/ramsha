using Ramsha.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Contracts;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Contracts;

public class TranslationsContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
        .DependsOn<TranslationsSharedModule>().DependsOn<AuthorizationModule>()
        .DependsOn<CommonContractsModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<TranslationsPermissionDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<TranslationsPermissionDefinitionProvider>());
    }
}
