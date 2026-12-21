using System.Collections.Immutable;
using Microsoft.Extensions.Options;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Default <see cref="IResourcesDefinitionsProvider"/> backed by <see cref="RamshaLocalizationOptions.Resources"/>.
/// </summary>
/// <param name="options">Configured localization options.</param>
public class ConfigurationLocalizationResourcesProvider(
    IOptions<RamshaLocalizationOptions> options) : IResourcesDefinitionsProvider
{
    /// <inheritdoc />
    public Task<IReadOnlyList<ResourceDefinition>> GetAllResourcesAsync()
    {
        return Task.FromResult<IReadOnlyList<ResourceDefinition>>(
            options.Value.Resources.Values.ToImmutableArray());
    }
}

/// <summary>
/// Default <see cref="ILocalizationLanguagesProvider"/> backed by <see cref="RamshaLocalizationOptions"/>.
/// </summary>
/// <param name="options">Configured localization options.</param>
public class ConfigurationLocalizationLanguagesProvider(
    IOptions<RamshaLocalizationOptions> options) : ILocalizationLanguagesProvider
{
    /// <inheritdoc />
    public Task<LanguageInfo?> GetDefaultLanguage()
    {
        return Task.FromResult<LanguageInfo?>(options.Value.DefaultLanguage);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<LanguageInfo>> GetSupportedLanguagesAsync()
    {
        return Task.FromResult<IReadOnlyList<LanguageInfo>>(options.Value.SupportedLanguages);
    }
}
