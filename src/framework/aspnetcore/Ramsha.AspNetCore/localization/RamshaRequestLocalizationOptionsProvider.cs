using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization;

namespace Ramsha.AspNetCore;

/// <summary>
/// Default <see cref="IRamshaRequestLocalizationOptionsProvider"/> reading live supported languages
/// and defaults from <see cref="ILocalizationLanguagesProvider"/> on every request.
/// </summary>
public class RamshaRequestLocalizationOptionsProvider(IServiceScopeFactory scopeFactory)
    : IRamshaRequestLocalizationOptionsProvider
{
    private Action<RequestLocalizationOptions>? _optionsAction;

    /// <inheritdoc />
    public virtual void InitializeOptions(Action<RequestLocalizationOptions>? optionsAction = null)
        => _optionsAction = optionsAction;

    /// <inheritdoc />
    public virtual async Task<RequestLocalizationOptions> GetOptionsAsync()
    {
        // Read current provider state, rather than retaining the first request's
        // languages/default forever. This also observes changes from other nodes.
        await using var scope = scopeFactory.CreateAsyncScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IOptions<RamshaLocalizationOptions>>().Value;
        var provider = scope.ServiceProvider.GetRequiredService<ILocalizationLanguagesProvider>();
        var languages = await provider.GetSupportedLanguagesAsync();
        var defaultLanguage = await provider.GetDefaultLanguage();
        var cultures = languages.Select(l => CultureInfo.GetCultureInfo(l.Culture)).DistinctBy(c => c.Name).ToArray();
        if (cultures.Length == 0)
        {
            cultures = configuration.SupportedLanguages.Select(l => CultureInfo.GetCultureInfo(l.Culture))
                .Append(CultureInfo.GetCultureInfo(configuration.DefaultLanguage.Culture)).DistinctBy(c => c.Name).ToArray();
        }

        var preferred = defaultLanguage?.Culture ?? configuration.DefaultLanguage.Culture;
        var defaultCulture = cultures.FirstOrDefault(c => string.Equals(c.Name, preferred, StringComparison.OrdinalIgnoreCase)) ?? cultures[0];
        var options = new RequestLocalizationOptions
        {
            SupportedCultures = cultures,
            SupportedUICultures = cultures,
            DefaultRequestCulture = new RequestCulture(defaultCulture)
        };
        foreach (var configure in scope.ServiceProvider.GetRequiredService<IOptions<RamshaRequestLocalizationOptions>>()
            .Value.RequestLocalizationOptionConfigurators)
        {
            await configure(scope.ServiceProvider, options);
        }

        _optionsAction?.Invoke(options);
        return options;
    }
}
