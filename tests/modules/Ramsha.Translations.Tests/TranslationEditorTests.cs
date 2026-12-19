using System.Linq.Expressions;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Caching;
using Ramsha.Localization;
using Ramsha.Translations.Application;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;

namespace Ramsha.Tests;

public sealed class TranslationEditorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ramsha-editor-" + Guid.NewGuid());

    [Fact]
    public async Task Editor_combines_json_database_and_inherited_values_without_mislabeling_inherited_overrides()
    {
        using var database = new TranslationTestDatabase();
        Assert.True((await database.Manager.Create("ar")).Succeeded);
        Assert.True((await database.Manager.Create("ar-YE")).Succeeded); // Inactive languages are editable.
        await using var db = database.OpenContext();
        foreach (var (key, resource, culture, value) in new[]
        {
            ("Inherited", "Base", "ar", "base DB"),
            ("Greeting", "App", "ar-YE", "DB {{name}}"),
            ("OnlyDb", "App", "ar-YE", ""),
            ("OtherCulture", "App", "en", "not selected")
        })
        {
            var translation = new Translation(key, resource, culture);
            translation.SetValue(value);
            db.Set<Translation>().Add(translation);
        }
        await db.SaveChangesAsync();
        Write("Base", "ar", "{\"Inherited\":\"base JSON\",\"Greeting\":\"base\"}");
        Write("App", "ar", "{\"Greeting\":\"JSON {{name}}\",\"OnlyJson\":\"JSON\"}");
        Write("App", "ar-YE", "{\"Regional.Key_one\":\"regional\"}");
        var languages = new Mock<ILanguageRepository>();
        languages.Setup(r => r.FindAsync(It.IsAny<Expression<Func<Language, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<Language, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<Language, bool>> predicate, IEnumerable<Expression<Func<Language, object>>>? _, CancellationToken ct)
                => db.Set<Language>().FirstOrDefaultAsync(predicate, ct));
        var translations = new Mock<ITranslationRepository>();
        translations.Setup(r => r.GetListAsync(It.IsAny<Expression<Func<Translation, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<Translation, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<Translation, bool>> predicate, IEnumerable<Expression<Func<Translation, object>>>? _, CancellationToken ct)
                => db.Set<Translation>().Where(predicate).ToListAsync(ct));
        var services = new ServiceCollection().AddLogging();
        services.AddRamshaLocalizationServices();
        services.AddSingleton(languages.Object).AddSingleton(translations.Object);
        services.AddSingleton(database.TextManager);
        services.AddTransient<TranslationsResourcesStore>();
        services.Configure<RamshaLocalizationOptions>(o =>
        {
            o.ResourcesPath = _root;
            o.Resources.Add("Base");
            o.Resources.Add("App").Extend("Base");
            o.ResourcesStores.Add<TranslationsResourcesStore>();
        });
        var cache = new Mock<IRamshaCache>();
        cache.Setup(c => c.GetOrCreateAsync(It.IsAny<string>(),
                It.IsAny<Func<CancellationToken, ValueTask<Dictionary<string, string>>>>(),
                It.IsAny<RamshaCacheEntryOptions>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Func<CancellationToken, ValueTask<Dictionary<string, string>>> factory,
                RamshaCacheEntryOptions? _, IEnumerable<string>? _, CancellationToken ct) => factory(ct));
        services.AddSingleton(cache.Object);
        new TranslationsApplicationModule().BuildServices(new(services));
        using var provider = services.BuildServiceProvider();
        var editor = provider.GetRequiredService<ITranslationEditorService>();
        var before = CultureInfo.CurrentUICulture;
        var result = Assert.IsType<PagedResult<TranslationEntryDto>>(await editor.GetAsync("App", "ar-YE", new(100, 1)));
        Assert.Equal(before, CultureInfo.CurrentUICulture);
        var entries = result.Value.ToDictionary(e => e.Key);
        Assert.Equal(5, entries.Count);
        Assert.Equal("DB {{name}}", entries["Greeting"].Value);
        Assert.Equal("JSON {{name}}", entries["Greeting"].JsonValue);
        Assert.Equal("DB {{name}}", entries["Greeting"].OverrideValue);
        Assert.True(entries["Greeting"].HasOverride);
        Assert.Equal("base DB", entries["Inherited"].Value);
        Assert.Equal("base JSON", entries["Inherited"].JsonValue);
        Assert.Null(entries["Inherited"].OverrideValue);
        Assert.False(entries["Inherited"].HasOverride);
        Assert.True(entries["OnlyDb"].HasOverride);
        Assert.Equal("", entries["OnlyDb"].OverrideValue);
        Assert.Null(entries["OnlyDb"].JsonValue);
        Assert.Equal("regional", entries["Regional.Key_one"].JsonValue);
        Assert.DoesNotContain("OtherCulture", entries.Keys);
        var page = Assert.IsType<PagedResult<TranslationEntryDto>>(await editor.GetAsync("App", "ar-YE", new(1, 2), "Only"));
        Assert.Single(page.Value);
        Assert.Equal(2, page.PagedInfo.Total);
        Assert.Equal("OnlyJson", page.Value[0].Key);
        var comparison = Assert.IsType<PagedResult<TranslationTextDto>>(
            await editor.GetListAsync(new("App", "ar", "ar-YE", new(100, 1))));
        var inherited = Assert.Single(comparison.Value, e => e.Key == "Inherited");
        Assert.Equal("base DB", inherited.BaseValue);
        Assert.Null(inherited.Value); // Target cannot borrow from its parent culture or base resource.
        Assert.False(inherited.HasOverride);
        var untranslated = Assert.IsType<PagedResult<TranslationTextDto>>(
            await editor.GetListAsync(new("App", "ar", "ar-YE", new(100, 1), OnlyEmpty: true)));
        Assert.Contains(untranslated.Value, e => e.Key == "Inherited");
        Assert.DoesNotContain(untranslated.Value, e => e.Key == "Greeting");
        var valueSearch = Assert.IsType<PagedResult<TranslationTextDto>>(
            await editor.GetListAsync(new("App", "ar", "ar-YE", new(100, 1), "base DB")));
        Assert.Equal("Inherited", Assert.Single(valueSearch.Value).Key);
        Assert.False((await editor.GetAsync("Missing", "ar-YE", new())).Succeeded);
        Assert.False((await editor.GetAsync("App", "not_a_culture!", new())).Succeeded);
        Assert.False((await editor.GetAsync("App", "ar-YE", new(201, 1))).Succeeded);
        Assert.False((await editor.GetAsync("App", "ar-YE", new(10, 0))).Succeeded);
        Assert.False((await editor.GetAsync("App", "fr", new())).Succeeded);
    }

    private void Write(string resource, string culture, string json)
    {
        var path = Path.Combine(_root, resource);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, culture + ".json"), json);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }
}
