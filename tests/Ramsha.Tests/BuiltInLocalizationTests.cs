using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Caching;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Tests;

public sealed class BuiltInLocalizationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ramsha-built-in-" + Guid.NewGuid());

    [Theory]
    [InlineData("ar")]
    [InlineData("en")]
    public async Task Every_framework_error_code_has_a_packaged_translation_and_localizes_by_default(string culture)
    {
        using var provider = Services().BuildServiceProvider();
        Assert.Equal(typeof(RamshaResource), provider.GetRequiredService<IOptions<RamshaErrorLocalizationOptions>>().Value.ResourceType);
        var strings = provider.GetRequiredService<IStringLocalizer<RamshaResource>>();
        var errors = provider.GetRequiredService<IRamshaErrorLocalizer>();
        await InCulture(culture, () =>
        {
            foreach (var field in typeof(RamshaErrorsCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.IsLiteral || field.FieldType != typeof(string)) continue;
                var code = (string)field.GetRawConstantValue()!;
                var translated = strings[code];
                Assert.False(translated.ResourceNotFound, code);
                Assert.False(string.IsNullOrWhiteSpace(translated.Value), code);
                Assert.NotEqual(code, translated.Value);
                var error = new RamshaErrorResult(RamshaResultStatus.Invalid, code);
                Assert.Equal(translated.Value, errors.Localize(error).Message);
                Assert.Null(error.Message);
                Assert.Equal("explicit", errors.Localize(error with { Message = "explicit" }).Message);
            }
        });
    }

    [Theory]
    [InlineData("ar-YE", "ليس لديك صلاحية لتنفيذ هذا الإجراء.")]
    [InlineData("en-US", "You do not have permission to perform this action.")]
    public async Task Regional_cultures_inherit_the_embedded_parent_language(string culture, string expected)
    {
        using var provider = Services().BuildServiceProvider();
        await InCulture(culture, () =>
            Assert.Equal(expected, provider.GetRequiredService<IRamshaErrorLocalizer>().Localize(RamshaResults.Forbidden()).Message));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Application_resource_inherits_defaults_and_overrides_keys_regardless_of_registration_order(bool configureFirst)
    {
        Directory.CreateDirectory(_root);
        await File.WriteAllTextAsync(Path.Combine(_root, "en.json"), "{\"Forbidden\":\"App denied\",\"Orders.NotFound\":\"Order missing\"}");
        var services = new ServiceCollection();
        if (configureFirst) ConfigureApp(services);
        Services(services);
        if (!configureFirst) ConfigureApp(services);
        using var provider = services.BuildServiceProvider();
        Assert.Equal(typeof(AppResource), provider.GetRequiredService<IOptions<RamshaErrorLocalizationOptions>>().Value.ResourceType);
        await InCulture("en-US", () =>
        {
            var errors = provider.GetRequiredService<IRamshaErrorLocalizer>();
            Assert.Equal("App denied", errors.Localize(RamshaResults.Forbidden()).Message);
            Assert.Equal("Order missing", errors.Localize(RamshaResults.NotFound("Orders.NotFound")).Message);
            Assert.Equal("The requested resource was not found.", errors.Localize(RamshaResults.NotFound()).Message);
            Assert.Equal("Unknown.App.Code", errors.Localize(RamshaResults.NotFound("Unknown.App.Code")).Message);
            var baseStrings = provider.GetRequiredService<IStringLocalizer<RamshaResource>>();
            Assert.Equal("You do not have permission to perform this action.", baseStrings[RamshaErrorsCodes.FORBIDDEN].Value);
        });
    }

    [Fact]
    public async Task Built_in_resource_is_visible_to_management_definitions_and_existing_json_can_override_it()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Ramsha"));
        await File.WriteAllTextAsync(Path.Combine(_root, "Ramsha", "en.json"), "{\"Forbidden\":\"Deployment override\"}");
        using var provider = Services().BuildServiceProvider();
        var definitions = await provider.GetRequiredService<IResourcesDefinitionsProvider>().GetAllResourcesAsync();
        Assert.Single(definitions, resource => resource.Name == "Ramsha");
        await InCulture("en", () =>
        {
            var strings = provider.GetRequiredService<IStringLocalizer<RamshaResource>>();
            Assert.Equal("Deployment override", strings[RamshaErrorsCodes.FORBIDDEN].Value);
            Assert.False(strings[RamshaErrorsCodes.NOT_FOUND].ResourceNotFound);
        });
    }

    private IServiceCollection Services(IServiceCollection? services = null)
    {
        services ??= new ServiceCollection();
        services.AddRamshaResultLocalization();
        services.AddRamshaLocalizationServices();
        services.Configure<RamshaLocalizationOptions>(options => options.ResourcesPath = _root);
        var cache = new Mock<IRamshaCache>();
        cache.Setup(c => c.GetOrCreateAsync(It.IsAny<string>(),
                It.IsAny<Func<CancellationToken, ValueTask<Dictionary<string, string>>>>(),
                It.IsAny<RamshaCacheEntryOptions>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Func<CancellationToken, ValueTask<Dictionary<string, string>>> factory,
                RamshaCacheEntryOptions? _, IEnumerable<string>? _, CancellationToken ct) => factory(ct));
        services.AddSingleton(cache.Object);
        return services;
    }

    private void ConfigureApp(IServiceCollection services)
    {
        services.Configure<RamshaLocalizationOptions>(options =>
            options.Resources.Add<AppResource>().Extend<RamshaResource>().SetPath(_root));
        services.Configure<RamshaErrorLocalizationOptions>(options => options.ResourceType = typeof(AppResource));
    }

    // Run the synchronous IStringLocalizer boundary without xUnit's sync context.
    private static Task InCulture(string culture, Action action) => Task.Run(() =>
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            action();
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    });

    [ResourceName("BuiltInLocalizationTests.App")]
    private sealed class AppResource;

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }
}
