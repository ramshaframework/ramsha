using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Settings;
using Moq;

namespace Ramsha.Tests;

public class SettingGroupsTests
{
    private static ServiceCollection Services()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Inventory:Inventory.Limit"] = "0", ["Inventory:Inventory.Enabled"] = "false"
        }).Build());
        services.AddSettingsServices();
        services.AddTransient<Definitions>();
        services.Configure<RamshaSettingsOptions>(o => { o.DefinitionProviders.Clear(); o.DefinitionProviders.Add<Definitions>(); });
        return services;
    }

    [Fact]
    public async Task Catalog_keeps_group_metadata_empty_groups_and_root_settings()
    {
        using var provider = Services().BuildServiceProvider();
        var store = provider.GetRequiredService<ISettingDefinitionStore>();
        var group = await store.FindGroupAsync("Inventory");
        Assert.NotNull(group);
        Assert.Equal("Inventory settings", group.DisplayName);
        Assert.Equal("Module policy", group.Description);
        Assert.Equal(3, (await store.GetByGroupAsync("Inventory")).Count);
        Assert.Equal(3, (await store.GetGroupsAsync()).Count); // Includes an empty group and a root definition's named group.
        Assert.NotNull(await store.FindGroupAsync("Empty"));
        Assert.Empty(await store.GetByGroupAsync("Empty"));
        Assert.Null((await store.FindAsync("Groups.Root"))!.GroupName);
        Assert.Null(await store.FindGroupAsync("Missing"));
    }

    [Fact]
    public async Task Server_group_reader_resolves_runtime_values_and_never_includes_other_groups_or_roots()
    {
        using var provider = Services().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<ISettingGroupReader>();
        var values = await reader.GetAsync("Inventory");
        Assert.Equal(3, values.Count);
        Assert.Equal(0, values["Inventory.Limit"]);
        Assert.Equal(false, values["Inventory.Enabled"]);
        Assert.Equal("", values["Inventory.Text"]);
        Assert.Empty(await reader.GetAsync("Empty"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => reader.GetAsync("Missing"));
    }

    [Fact]
    public async Task Replacement_definition_store_is_used_by_group_reading_and_legacy_stores_get_default_group_support()
    {
        var catalog = new ExternalDefinitions();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        // Registered before AddSettingsServices: the framework must not overwrite the custom store.
        services.AddSingleton<ISettingDefinitionStore>(catalog);
        services.AddSettingsServices();
        using var provider = services.BuildServiceProvider();
        Assert.Same(catalog, provider.GetRequiredService<ISettingDefinitionStore>());
        ISettingDefinitionStore store = catalog;
        Assert.Equal("External", Assert.Single(await store.GetGroupsAsync()).Name);
        Assert.Single(await store.GetByGroupAsync("External"));
        using var scope = provider.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<ISettingGroupReader>();
        Assert.Equal(7, (await reader.GetAsync("External"))["External.Value"]);
        // Demonstrates reads use the contract, not a once-only snapshot of static definitions.
        catalog.Value.DefaultValue = 9;
        Assert.Equal(9, (await reader.GetAsync("External"))["External.Value"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Invalid_group_names_are_rejected(string name)
    {
        var definitions = new Mock<ISettingDefinitionProvider>();
        definitions.Setup(d => d.Define(It.IsAny<ISettingDefinitionContext>()))
            .Callback<ISettingDefinitionContext>(c => c.Group(name, _ => { }));
        using var services = new ServiceCollection().AddSingleton(definitions.Object).BuildServiceProvider();
        var options = new RamshaSettingsOptions(); options.DefinitionProviders.Add<ISettingDefinitionProvider>();
        var store = new InMemorySettingDefinitionStore(services, Options.Create(options));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetAllAsync());
    }

    [Fact]
    public async Task Names_remain_unique_across_groups()
    {
        var definitions = new Mock<ISettingDefinitionProvider>();
        definitions.Setup(d => d.Define(It.IsAny<ISettingDefinitionContext>())).Callback<ISettingDefinitionContext>(context =>
        {
            context.Group("One", g => g.Setting("Same", 1));
            context.Group("Two", g => g.Setting("Same", 2));
        });
        using var services = new ServiceCollection().AddSingleton(definitions.Object).BuildServiceProvider();
        var options = new RamshaSettingsOptions(); options.DefinitionProviders.Add<ISettingDefinitionProvider>();
        var store = new InMemorySettingDefinitionStore(services, Options.Create(options));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetAllAsync());
    }

    public class Definitions : ISettingDefinitionProvider
    {
        public void Define(ISettingDefinitionContext context)
        {
            context.Group("Inventory", g =>
            {
                g.DisplayName("Inventory settings").Description("Module policy");
                g.Setting("Inventory.Limit", 25);
                g.Setting("Inventory.Enabled", true);
                g.Setting("Inventory.Text", "");
            });
            context.Group("Empty", _ => { });
            context.Setting("Groups.Root", 1);
            var legacy = SettingDefinition.Create("LegacyGrouped", 2); legacy.GroupName = "Legacy";
            context.Setting(legacy);
        }
    }

    // Represents an independent definition source. Only the pre-existing two methods are implemented.
    private class ExternalDefinitions : ISettingDefinitionStore
    {
        public SettingDefinition Value { get; } = SettingDefinition.Create("External.Value", 7);
        public ExternalDefinitions() => Value.GroupName = "External";
        public Task<SettingDefinition?> FindAsync(string name) => Task.FromResult(name == Value.Name ? Value : null);
        public Task<IReadOnlyList<SettingDefinition>> GetAllAsync() => Task.FromResult<IReadOnlyList<SettingDefinition>>([Value]);
    }
}
