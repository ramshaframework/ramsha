using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Caching;
using Ramsha.Localization;
using Ramsha.Translations.Domain;

namespace Ramsha.Tests;

public sealed class LocalizationResourceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ramsha-localization-" + Guid.NewGuid());

    [Fact]
    public void Client_classification_is_explicit_fluent_and_does_not_opt_in_ancestors()
    {
        var resources = new ResourceDefinitions();
        var parent = resources.Add("Private");
        var child = resources.Add("Ui").Extend("Private");
        Assert.False(parent.IsClient);
        Assert.False(child.IsClient);
        Assert.Same(child, child.ExposeToClient());
        Assert.True(child.IsClient);
        Assert.False(parent.IsClient);
        Assert.Same(child, child.ExposeToClient(false));
        Assert.False(child.IsClient);
    }

    [Fact]
    public void AddStore_is_fluent_and_deduplicates_without_recursion()
    {
        var resource = new ResourceDefinitions().Add("Test");
        Assert.Same(resource, resource.AddStore("J", "T", "J"));
        Assert.Equal(new[] { "J", "T" }, resource.Stores);
        resource.WithStores(["T", "T"]);
        Assert.Equal(new[] { "T" }, resource.Stores);
        Assert.Throws<ArgumentException>(() => resource.AddStore(" "));
    }

    [Fact]
    public void Diamond_inheritance_is_topologically_ordered_and_cycles_fail()
    {
        var options = new RamshaLocalizationOptions();
        var common = options.Resources.Add("Common");
        var left = options.Resources.Add("Left").Extend("Common");
        var right = options.Resources.Add("Right").Extend("Common");
        var root = options.Resources.Add("Root").Extend("Left").Extend("Right");
        using var services = new ServiceCollection().BuildServiceProvider();
        var loader = Loader(options, services);
        Assert.Equal(new[] { "Common", "Left", "Right", "Root" }, loader.ResolveResourceHierarchy(root).Select(r => r.Name));
        common.Extend("Root");
        Assert.Throws<InvalidOperationException>(() => loader.ResolveResourceHierarchy(root));
    }

    [Fact]
    public void Missing_extended_resource_fails_instead_of_silently_disappearing()
    {
        var options = new RamshaLocalizationOptions();
        var root = options.Resources.Add("Root").Extend("Missing");
        using var services = new ServiceCollection().BuildServiceProvider();
        Assert.Throws<InvalidOperationException>(() => Loader(options, services).ResolveResourceHierarchy(root));
    }

    [Fact]
    public async Task Json_cultures_are_exact_and_parent_fallback_never_overwrites_specific_values()
    {
        Directory.CreateDirectory(_root);
        await File.WriteAllTextAsync(Path.Combine(_root, "ar.json"), "{\"hello\":\"general\",\"fallback\":\"parent\"}");
        await File.WriteAllTextAsync(Path.Combine(_root, "ar-YE.json"), "{\"hello\":\"specific\"}");
        var options = new RamshaLocalizationOptions();
        var resource = options.Resources.Add("Test").SetPath(_root);
        options.ResourcesStores.Add<JsonLocalizationResourcesStore>();
        using var store = new JsonLocalizationResourcesStore(Options.Create(options), NullLogger<JsonLocalizationResourcesStore>.Instance, Mock.Of<IRamshaCache>());
        using var services = new ServiceCollection().AddSingleton(store).BuildServiceProvider();
        var loader = Loader(options, services);
        var all = await loader.LoadFromStoresAsync(resource, [resource], CultureInfo.GetCultureInfo("ar-YE"), true);
        Assert.Equal("specific", all["hello"]);
        Assert.Equal("parent", all["fallback"]);
        var exact = await loader.LoadFromStoresAsync(resource, [resource], CultureInfo.GetCultureInfo("ar-YE"), false);
        Assert.Equal("specific", exact["hello"]);
        Assert.False(exact.ContainsKey("fallback"));
        var invariant = await loader.LoadFromStoresAsync(resource, [resource], CultureInfo.InvariantCulture, false);
        Assert.Equal("general", invariant["hello"]);
    }

    [Fact]
    public async Task Json_store_tolerates_database_only_resources_without_a_directory()
    {
        var options = new RamshaLocalizationOptions();
        var resource = options.Resources.Add("DatabaseOnly").SetPath(Path.Combine(_root, "missing"));
        using var store = new JsonLocalizationResourcesStore(Options.Create(options), NullLogger<JsonLocalizationResourcesStore>.Instance, Mock.Of<IRamshaCache>());
        var values = new Dictionary<string, string>();
        await store.FillAsync(values, resource, [resource], "ar");
        Assert.Empty(values);
    }

    [Fact]
    public async Task Database_store_honors_resource_order_not_query_row_order()
    {
        var definitions = new ResourceDefinitions();
        var parent = definitions.Add("Parent");
        var child = definitions.Add("Child");
        Translation Text(string resource, string value)
        {
            var text = new Translation("hello", resource, "ar");
            text.SetValue(value);
            return text;
        }
        var repository = new Mock<ITranslationRepository>();
        repository.Setup(r => r.GetListAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Translation, bool>>>(),
            It.IsAny<IEnumerable<System.Linq.Expressions.Expression<Func<Translation, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Text("Child", "specific"), Text("Parent", "base")]);
        var result = new Dictionary<string, string>();
        await new TranslationsResourcesStore(repository.Object).FillAsync(result, child, [parent, child], "ar");
        Assert.Equal("specific", result["hello"]);
    }

    [Fact]
    public void Formatted_missing_strings_keep_resource_not_found_metadata()
    {
        var loader = new Mock<IRamshaResourcesLoader>();
        loader.Setup(l => l.LoadAsync(It.IsAny<ResourceDefinition>(), It.IsAny<CultureInfo>(), true))
            .ReturnsAsync(new Dictionary<string, string>());
        var localizer = new RamshaStringLocalizer(new ResourceDefinitions().Add("Test"), loader.Object);
        var value = localizer["Missing {0}", "key"];
        Assert.True(value.ResourceNotFound);
        Assert.Equal("Missing key", value.Value);
    }

    [Fact]
    public async Task Json_changes_invalidate_every_resource_sharing_the_directory()
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, "ar.json");
        await File.WriteAllTextAsync(file, "{\"hello\":\"before\"}");
        var options = new RamshaLocalizationOptions();
        var first = options.Resources.Add("First").SetPath(_root);
        var second = options.Resources.Add("Second").SetPath(_root);
        var invalidated = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cache = new Mock<IRamshaCache>();
        cache.Setup(c => c.RemoveByTagAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<string> tags, CancellationToken _) => invalidated.TrySetResult(tags.ToArray()))
            .Returns(ValueTask.CompletedTask);
        using var store = new JsonLocalizationResourcesStore(Options.Create(options), NullLogger<JsonLocalizationResourcesStore>.Instance, cache.Object);
        await store.FillAsync(new Dictionary<string, string>(), first, [first, second], "ar");
        await File.WriteAllTextAsync(file, "{\"hello\":\"after\"}");
        var tags = await invalidated.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains(RamshaResourcesLoader.ResourceTagPrefix + "First", tags);
        Assert.Contains(RamshaResourcesLoader.ResourceTagPrefix + "Second", tags);
    }

    private static RamshaResourcesLoader Loader(RamshaLocalizationOptions options, ServiceProvider services)
        => new(Options.Create(options), Mock.Of<IRamshaCache>(), Mock.Of<ILocalizationLanguagesProvider>(), services.GetRequiredService<IServiceScopeFactory>());

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }
}
