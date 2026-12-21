using Microsoft.Extensions.DependencyInjection;
using Ramsha.EntityFrameworkCore;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Persistence;

/// <summary>
/// Persistence module registering the translations EF Core DbContext and repositories.
/// </summary>
public class TranslationsPersistenceModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<TranslationsDomainModule>()
            .DependsOn<EntityFrameworkCoreModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddRamshaDbContext<ITranslationsDbContext, TranslationsDbContext>(options =>
        {
            options
                .AddRepository<Translation, ITranslationRepository, EfCoreTranslationRepository>()
                .AddRepository<Language, ILanguageRepository, EfCoreLanguageRepository>();
        });
    }
}
