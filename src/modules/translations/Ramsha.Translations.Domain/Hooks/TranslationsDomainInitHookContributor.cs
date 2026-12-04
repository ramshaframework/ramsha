using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization;

namespace Ramsha.Translations.Domain;

public class TranslationsDomainInitHookContributor(IOptions<RamshaLocalizationOptions> options) : IInitHookContributor
{
    public Task OnInitialize(InitContext context)
        => context.ServiceProvider.GetRequiredService<LanguageManager>().InitializeAsync(options.Value);
}
