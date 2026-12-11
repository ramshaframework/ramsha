using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization;

namespace Ramsha.Translations.Shared;

public class TranslationsSharedModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<LocalizationModule>();

    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaTranslations"))
                options.Resources.Add<RamshaTranslationsResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaTranslationsResource>("Ramsha.Translations.Shared.Resources.Translations");
            if (!options.Resources.ContainsKey("RamshaTranslationsUi"))
                options.Resources.Add<RamshaTranslationsUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaTranslationsUiResource>("Ramsha.Translations.Shared.Resources.TranslationsUi");
        });
    }
}
