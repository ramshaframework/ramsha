using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;
using Ramsha.Translations.Domain;
using Ramsha.Translations.Application;

namespace Ramsha.Tests;

public class TranslationLanguageTests
{
    [Fact]
    public async Task Fresh_seed_activates_configured_languages_and_specific_default_and_is_repeatable()
    {
        using var test = new TranslationTestDatabase();
        var options = new RamshaLocalizationOptions
        {
            DefaultLanguage = new("ar-YE", "Arabic Yemen"),
            SupportedLanguages = [new("ar-YE", "Arabic Yemen"), new("en-US", "English")]
        };
        var hook = new TranslationsDomainInitHookContributor(Options.Create(options));
        await hook.OnInitialize(new(test.Services));
        await hook.OnInitialize(new(test.Services));
        await using var db = test.OpenContext();
        var languages = await db.Set<Language>().ToListAsync();
        var current = Assert.Single(languages, l => l.IsDefault);
        Assert.Equal("ar-YE", current.Culture);
        Assert.True(current.IsActive);
        Assert.True(current.ToDto().IsActive);
        Assert.True(current.ToDto().IsDefault);
        Assert.True(Assert.Single(languages, l => l.Culture == "en-US").IsActive);
        Assert.Equal(languages.Count, languages.Select(l => l.Culture).Distinct().Count());
    }

    [Fact]
    public async Task Startup_repairs_legacy_inactive_default_without_reactivating_all_languages()
    {
        using var test = new TranslationTestDatabase();
        await test.Manager.Create("ar");
        await test.Manager.Create("en");
        await using (var legacy = test.OpenContext())
            await legacy.Database.ExecuteSqlRawAsync("UPDATE RamshaLanguages SET IsDefault = 1 WHERE Culture = 'ar'");
        await new TranslationsDomainInitHookContributor(Options.Create(new RamshaLocalizationOptions())).OnInitialize(new(test.Services));
        await using var db = test.OpenContext();
        var rows = await db.Set<Language>().ToListAsync();
        Assert.True(Assert.Single(rows, l => l.Culture == "ar").IsDefault);
        Assert.True(Assert.Single(rows, l => l.Culture == "ar").IsActive);
        Assert.False(Assert.Single(rows, l => l.Culture == "en").IsActive);
    }

    [Fact]
    public async Task Invalid_default_target_does_not_unset_existing_default()
    {
        using var test = new TranslationTestDatabase();
        await SetupDefault(test);
        await test.Manager.Create("en");
        Assert.False((await test.Manager.SetDefaultByCulture("fr")).Succeeded);
        Assert.False((await test.Manager.SetDefaultByCulture("en")).Succeeded);
        await using var db = test.OpenContext();
        Assert.Equal("ar", (await db.Set<Language>().SingleAsync(l => l.IsDefault)).Culture);
    }

    [Fact]
    public async Task Default_cannot_be_deleted_or_deactivated_but_can_be_replaced()
    {
        using var test = new TranslationTestDatabase();
        await SetupDefault(test);
        Assert.False((await test.Manager.DeleteByCulture("ar")).Succeeded);
        Assert.False((await test.Manager.DeactivateByCulture("ar")).Succeeded);
        await test.Manager.Create("en");
        await test.Manager.ActivateByCulture("en");
        Assert.True((await test.Manager.SetDefaultByCulture("en")).Succeeded);
        Assert.True((await test.Manager.DeactivateByCulture("ar")).Succeeded);
        await using var db = test.OpenContext();
        var current = await db.Set<Language>().SingleAsync(l => l.IsDefault);
        Assert.Equal("en", current.Culture);
        Assert.True(current.IsActive);
    }

    [Fact]
    public async Task Failed_default_commit_preserves_original_flags_in_sqlite()
    {
        using var test = new TranslationTestDatabase();
        await SetupDefault(test);
        await test.Manager.Create("en");
        await test.Manager.ActivateByCulture("en");
        test.FailCommit = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => test.Manager.SetDefaultByCulture("en"));
        await using var db = test.OpenContext();
        Assert.Equal("ar", (await db.Set<Language>().SingleAsync(l => l.IsDefault)).Culture);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad/culture!")]
    public async Task Invalid_cultures_are_rejected(string culture)
    {
        using var test = new TranslationTestDatabase();
        Assert.False((await test.Manager.Create(culture)).Succeeded);
        Assert.False((await test.Manager.SetDefaultByCulture(culture)).Succeeded);
    }

    [Fact]
    public async Task Culture_names_are_normalized_and_duplicate_cultures_rejected()
    {
        using var test = new TranslationTestDatabase();
        var created = await test.Manager.Create("EN-us");
        Assert.True(created.Succeeded);
        Assert.Equal("en-US", created.Value!.Culture);
        Assert.False((await test.Manager.Create("en-US")).Succeeded);
    }

    internal static async Task SetupDefault(TranslationTestDatabase test)
    {
        await test.Manager.Create("ar");
        await test.Manager.ActivateByCulture("ar");
        await test.Manager.SetDefaultByCulture("ar");
    }
}
