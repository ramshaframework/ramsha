using Ramsha.Localization;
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
        .DependsOn<TranslationsSharedModule>().DependsOn<LocalizationModule>()
        .DependsOn<CommonContractsModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaTranslations"))
                options.Resources.Add<RamshaTranslationsResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaTranslationsResource>("Ramsha.Translations.Contracts.Resources.Translations");
            if (!options.Resources.ContainsKey("RamshaTranslationsUi"))
                options.Resources.Add<RamshaTranslationsUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaTranslationsUiResource>("Ramsha.Translations.Contracts.Resources.TranslationsUi");
        });
    }
}
