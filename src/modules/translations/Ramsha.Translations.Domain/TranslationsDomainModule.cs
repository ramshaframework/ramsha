using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Domain;
using Ramsha.Localization;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Domain module registering translation managers, dynamic localization store, language provider, and startup hook.
/// </summary>
public class TranslationsDomainModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<TranslationsSharedModule>()
            .DependsOn<CommonDomainModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddRamshaDomainManager<TranslationsManager>();
        context.Services.AddRamshaDomainManager<LanguageManager>();
        // The configured concrete store must be resolvable without host adapters.
        context.Services.TryAddTransient<TranslationsResourcesStore>();

        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            options.ResourcesStores.Add<TranslationsResourcesStore>();
        });

        context.Services.Replace(
            ServiceDescriptor.Transient<ILocalizationLanguagesProvider, TranslationsLanguagesProvider>());

        context.Services.Configure<RamshaHooksOptions>(options =>
        {
            options.InitHookContributors.Add<TranslationsDomainInitHookContributor>();
        });
    }
}
