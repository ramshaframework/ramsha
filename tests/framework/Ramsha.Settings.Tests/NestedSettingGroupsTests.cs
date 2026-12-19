using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Tests;

public class NestedSettingGroupsTests
{
    private static InMemorySettingDefinitionStore Catalog(Action<ISettingDefinitionContext> define, out ServiceProvider services)
    {
        var provider = new Mock<ISettingDefinitionProvider>();
        provider.Setup(p => p.Define(It.IsAny<ISettingDefinitionContext>())).Callback(define);
        services = new ServiceCollection().AddSingleton(provider.Object).BuildServiceProvider();
        var options = new RamshaSettingsOptions(); options.DefinitionProviders.Add<ISettingDefinitionProvider>();
        return new(services, Options.Create(options));
    }

    [Fact]
    public async Task Nested_groups_use_explicit_full_names_and_do_not_inherit_provider_restrictions()
    {
        ISettingDefinitionStore catalog = Catalog(context =>
        {
            context.Group("Nested", parent =>
            {
                parent.Setting("Nested.Direct", 1);
                parent.Group("Nested.Child", child =>
                {
                    child.Setting("Nested.Child.Value", 2);
                    child.Group("UnprefixedGrandchild", leaf => leaf.Setting("Nested.Leaf.Value", 3));
                });
                parent.Providers(["G"]);
            });
            context.Group("Nested.Child.NotAnActualChild", group => group.Setting("Nested.Unrelated", 4));
        }, out var services);
        using (services)
        {
            Assert.Null((await catalog.FindGroupAsync("Nested"))!.ParentName);
            Assert.Equal("Nested", (await catalog.FindGroupAsync("Nested.Child"))!.ParentName);
            Assert.Equal("Nested.Child", (await catalog.FindGroupAsync("UnprefixedGrandchild"))!.ParentName);
            Assert.Equal(1, Assert.Single(await catalog.GetByGroupAsync("Nested")).DefaultValue);
            Assert.Equal(3, (await catalog.GetByGroupAsync("Nested", true)).Count);
            Assert.Equal(2, (await catalog.GetByGroupAsync("Nested.Child", true)).Count);
            Assert.Empty((await catalog.FindAsync("Nested.Child.Value"))!.Providers);
            Assert.Equal(new[] { "G" }, (await catalog.FindAsync("Nested.Direct"))!.Providers);
            Assert.DoesNotContain(await catalog.GetByGroupAsync("Nested", true), d => d.Name == "Nested.Unrelated");
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("self")]
    [InlineData("cycle")]
    [InlineData("duplicate")]
    public async Task Invalid_hierarchies_are_rejected(string scenario)
    {
        ISettingDefinitionStore catalog = Catalog(context =>
        {
            context.Group("A", a => a.Group("B", _ => { }));
            switch (scenario)
            {
                case "missing": context.GetGroup("B")!.ParentName = "Missing"; break;
                case "self": context.GetGroup("A")!.ParentName = "A"; break;
                case "cycle": context.GetGroup("A")!.ParentName = "B"; break;
                case "duplicate": context.Group("B", _ => { }); break;
            }
        }, out var services);
        using (services) await Assert.ThrowsAnyAsync<Exception>(() => catalog.GetAllAsync());
    }

    [Fact]
    public async Task Many_resolution_batches_only_pending_allowed_names_and_preserves_null_false_zero_and_legacy_fallback()
    {
        var defs = new[] { SettingDefinition.Create("Zero", 8), SettingDefinition.Create("False", true),
            SettingDefinition.Create<string>("Null", "default"), SettingDefinition.Create("Legacy", "default"),
            SettingDefinition.Create("Restricted", "default") };
        defs[^1].Providers = ["M"];
        var catalog = new Mock<ISettingDefinitionStore>();
        catalog.Setup(c => c.FindAsync(It.IsAny<string>())).ReturnsAsync((string name) => defs.SingleOrDefault(d => d.Name == name));
        var first = new BatchResolver();
        var legacy = new Mock<ISettingValueResolver>();
        legacy.Setup(r => r.GetProviderName()).Returns("L");
        legacy.Setup(r => r.TryResolveAsync<object>(It.IsAny<SettingDefinition>()))
            .ReturnsAsync((SettingDefinition d) => new SettingResolution<object>(true, "legacy-value"));
        var providers = new Mock<ISettingValueResolverManager>();
        providers.SetupGet(p => p.Resolvers).Returns(new ISettingValueResolver[] { first, legacy.Object, new MemorySettingValueResolver() });
        var resolver = new SettingResolver(catalog.Object, providers.Object);
        var values = await resolver.ResolveManyAsync(defs.Select(d => d.Name).Append("Zero"));
        Assert.Equal(5, values.Count);
        Assert.Equal(0, values["Zero"]); Assert.Equal(false, values["False"]); Assert.Null(values["Null"]);
        Assert.Equal("legacy-value", values["Legacy"]); Assert.Equal("default", values["Restricted"]);
        Assert.Equal(1, first.Calls);
        Assert.DoesNotContain("Restricted", first.Requested);
        Assert.DoesNotContain("Injected", values.Keys);
        legacy.Verify(r => r.TryResolveAsync<object>(It.Is<SettingDefinition>(d => d.Name == "Legacy")), Times.Once);
        legacy.Verify(r => r.TryResolveAsync<object>(It.Is<SettingDefinition>(d => d.Name != "Legacy")), Times.Never);
    }

    [Fact]
    public async Task Custom_top_level_resolver_and_runtime_store_remain_compatible_without_batch_interfaces()
    {
        ISettingResolver custom = new LegacyResolver();
        Assert.Equal("custom:A", (await custom.ResolveManyAsync(["A", "A"]))["A"]);
        var store = new Mock<ISettingStore>();
        store.Setup(s => s.TryGetValueAsync<object>(It.IsAny<SettingDefinition>(), "G", ""))
            .ReturnsAsync(new SettingResolution<object>(true, false));
        IBatchSettingValueResolver provider = new GlobalSettingValueResolver(store.Object);
        var values = await provider.ResolveManyAsync([SettingDefinition.Create("Legacy.Flag", true)]);
        Assert.Equal(false, values["Legacy.Flag"]);
    }

    [Fact]
    public async Task Subclassed_global_resolver_uses_its_overridden_single_read_path()
    {
        IBatchSettingValueResolver provider = new DerivedGlobalResolver(Mock.Of<ISettingStore>());
        Assert.Equal("overridden", (await provider.ResolveManyAsync([SettingDefinition.Create("Value", "default")]))["Value"]);
    }

    private sealed class BatchResolver : ISettingValueResolver, IBatchSettingValueResolver
    {
        public int Calls { get; private set; }
        public string[] Requested { get; private set; } = [];
        public string GetProviderName() => "B";
        public Task<T?> ResolveAsync<T>(SettingDefinition def) => throw new InvalidOperationException("Batch path expected.");
        public Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IReadOnlyList<SettingDefinition> definitions)
        {
            Calls++; Requested = definitions.Select(d => d.Name).ToArray();
            return Task.FromResult<IReadOnlyDictionary<string, object?>>(new Dictionary<string, object?>
            { ["Zero"] = 0, ["False"] = false, ["Null"] = null, ["Injected"] = "must-ignore" });
        }
    }
    private sealed class LegacyResolver : ISettingResolver
    {
        public Task<T?> ResolveAsync<T>(string name) => Task.FromResult((T?)(object)("custom:" + name));
    }
    private sealed class DerivedGlobalResolver(ISettingStore store) : GlobalSettingValueResolver(store)
    {
        public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
            => Task.FromResult(new SettingResolution<T>(true, (T?)(object)"overridden"));
    }
}
