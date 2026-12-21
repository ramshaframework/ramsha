using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Application;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Application;

/// <summary>
/// Application module registering translation/language services and domain event handlers.
/// </summary>
public class TranslationsApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<TranslationsContractsModule>()
            .DependsOn<TranslationsDomainModule>()
            .DependsOn<CommonApplicationModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);

        context.PrepareOptions<LocalMessagingOptions>(options =>
        {
            options.AddMessagesFromAssembly<TranslationsApplicationModule>();
        });
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddRamshaService<ITranslationsService, TranslationsService>();
        context.Services.AddRamshaService<ILanguagesService, LanguagesService>();
        context.Services.AddRamshaService<ITranslationEditorService, TranslationEditorService>();
    }
}
