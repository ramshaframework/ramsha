using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.AspNetCore;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Tests;

public class RequestLocalizationTests
{
    [Fact]
    public async Task Subsequent_requests_observe_language_and_default_changes_without_restart()
    {
        var languages = new MutableLanguages();
        using var services = Services(languages);
        var provider = new RamshaRequestLocalizationOptionsProvider(services.GetRequiredService<IServiceScopeFactory>());
        var first = await provider.GetOptionsAsync();
        Assert.Equal("ar", first.DefaultRequestCulture.Culture.Name);
        languages.Items = [new("en-US", "English")];
        languages.Default = languages.Items[0];
        var next = await provider.GetOptionsAsync();
        Assert.Equal("en-US", next.DefaultRequestCulture.Culture.Name);
        Assert.Equal(new[] { "en-US" }, next.SupportedUICultures!.Select(c => c.Name));
        Assert.NotSame(first, next);
    }

    [Fact]
    public async Task Empty_provider_falls_back_to_configuration_not_framework_en_us_default()
    {
        using var services = Services(new MutableLanguages { Items = [], Default = null });
        var provider = new RamshaRequestLocalizationOptionsProvider(services.GetRequiredService<IServiceScopeFactory>());
        var options = await provider.GetOptionsAsync();
        Assert.Equal("ar", options.DefaultRequestCulture.Culture.Name);
        Assert.Contains(options.SupportedCultures!, c => c.Name == "ar");
    }

    private static ServiceProvider Services(ILocalizationLanguagesProvider languages)
        => new ServiceCollection().AddSingleton(languages)
            .AddSingleton<IOptions<RamshaLocalizationOptions>>(Options.Create(new RamshaLocalizationOptions()))
            .AddSingleton<IOptions<RamshaRequestLocalizationOptions>>(Options.Create(new RamshaRequestLocalizationOptions()))
            .BuildServiceProvider();

    private sealed class MutableLanguages : ILocalizationLanguagesProvider
    {
        public LanguageInfo[] Items { get; set; } = [new("ar", "Arabic")];
        public LanguageInfo? Default { get; set; } = new("ar", "Arabic");
        public Task<IReadOnlyList<LanguageInfo>> GetSupportedLanguagesAsync() => Task.FromResult<IReadOnlyList<LanguageInfo>>(Items);
        public Task<LanguageInfo?> GetDefaultLanguage() => Task.FromResult(Default);
    }
}
