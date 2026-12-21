using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Initialization hook seeding and normalizing configured languages on startup.
/// </summary>
public class TranslationsDomainInitHookContributor(IOptions<RamshaLocalizationOptions> options) : IInitHookContributor
{
    /// <inheritdoc />
    public Task OnInitialize(InitContext context)
        => context.ServiceProvider.GetRequiredService<LanguageManager>().InitializeAsync(options.Value);
}
