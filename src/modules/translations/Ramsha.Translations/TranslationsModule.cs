using Ramsha.Translations.Api;
using Ramsha.Translations.Application;
using Ramsha.Translations.Persistence;

namespace Ramsha.Translations;

/// <summary>
/// Aggregate module composing translations application, API, and persistence layers.
/// </summary>
public class TranslationsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
            .DependsOn<TranslationsApplicationModule>()
            .DependsOn<TranslationsApiModule>()
            .DependsOn<TranslationsPersistenceModule>();
    }
}
