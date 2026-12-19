using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization.Abstractions;
using Ramsha.Settings;

namespace Ramsha.Tests;

public class SettingDefinitionConfigurationTests
{
    private sealed class Provider(Action<ISettingDefinitionContext>[] definitions) : ISettingDefinitionProvider
    {
        // Convention discovery sees this fixture in integration hosts too. Only explicitly
        // registered instances carry callbacks; discovered instances must be harmless.
        public Provider() : this([]) { }
        public void Define(ISettingDefinitionContext context)
        {
            foreach (var define in definitions) define(context);
        }
    }

    private static ServiceProvider Create(params Action<ISettingDefinitionContext>[] definitions)
    {
        var services = new ServiceCollection();
        services.AddSingleton(new Provider(definitions));
        services.AddSingleton<ISettingDefinitionStore>(sp => new InMemorySettingDefinitionStore(sp,
            Options.Create(new RamshaSettingsOptions { DefinitionProviders = { typeof(Provider) } })));
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Group_configuration_extends_the_original_group_regardless_of_provider_order(bool extensionFirst)
    {
        Action<ISettingDefinitionContext> original = c => c.Group("Identity", g =>
            g.Setting<int>("Identity:Length", 8).Providers(["G"]));
        Action<ISettingDefinitionContext> extension = c => c.ConfigureGroup("Identity", g =>
        {
            g.DisplayName("Application Identity");
            g.Setting<bool>("ERP:EmployeeLink", false).Providers(["U"]);
        });
        using var host = Create(extensionFirst ? [extension, original] : [original, extension]);
        var store = host.GetRequiredService<ISettingDefinitionStore>();
        var group = Assert.Single(await store.GetGroupsAsync());
        Assert.Equal("Identity", group.Name);
        Assert.Equal("Application Identity", group.DisplayName);
        Assert.Equal(2, group.SettingDefinitions.Count);
        var setting = await store.FindAsync("ERP:EmployeeLink");
        Assert.NotNull(setting);
        Assert.Equal("Identity", setting.GroupName);
        Assert.Equal(false, setting.DefaultValue);
        Assert.Equal(new[] { "G" }, (await store.FindAsync("Identity:Length"))!.Providers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Editor_metadata_can_be_configured_without_redefining_settings_or_changing_access(bool extensionFirst)
    {
        Action<ISettingDefinitionContext> original = c => c.Group("Ui", g =>
            g.Setting<string>("Ui:Theme", "{}").Providers(["G", "U"]).UserEditable().ExposeToClient());
        Action<ISettingDefinitionContext> extension = c => c.ConfigureSetting("Ui:Theme", s =>
            s.ShowInSettingsEditor(false).Editor("theme"));
        using var host = Create(extensionFirst ? [extension, original] : [original, extension]);
        var definition = await host.GetRequiredService<ISettingDefinitionStore>().FindAsync("Ui:Theme");
        Assert.NotNull(definition);
        Assert.False(definition.ShowInSettingsEditor); Assert.Equal("theme", definition.Editor);
        Assert.True(definition.IsVisibleToClients); Assert.True(definition.IsUserEditable);
        Assert.Equal(new[] { "G", "U" }, definition.Providers); Assert.Equal("{}", definition.DefaultValue);
    }

    [Fact]
    public async Task Nested_groups_added_by_configuration_are_indexed_before_targeted_configuration()
    {
        var calls = 0;
        using var host = Create(
            c => c.ConfigureSetting("Nested:Value", s =>
            {
                calls++;
                s.DisplayName("Configured setting").Providers(["U"]).UserEditable().ExposeToClient();
            }),
            c => c.ConfigureGroup("Nested", g => g.Description("Configured group")),
            c => c.ConfigureGroup("Root", g => g.Group("Nested", nested =>
                nested.Setting<string>("Nested:Value", "baseline").Providers(["G"]))),
            c => c.Group("Root", _ => { }));
        var store = host.GetRequiredService<ISettingDefinitionStore>();
        var setting = await store.FindAsync("Nested:Value");
        Assert.NotNull(setting);
        Assert.Equal("Configured setting", setting.DisplayName);
        Assert.Equal("baseline", setting.DefaultValue);
        Assert.Equal(typeof(string), setting.ValueType);
        Assert.Equal(new[] { "U" }, setting.Providers); // Existing Providers replaces, not appends.
        Assert.True(setting.IsUserEditable);
        Assert.True(setting.IsVisibleToClients);
        var nested = await store.FindGroupAsync("Nested");
        Assert.NotNull(nested);
        Assert.Equal("Root", nested.ParentName);
        Assert.Equal("Configured group", nested.Description);
        Assert.Single(await store.GetByGroupAsync("Root", includeChildren: true));
        Assert.Empty(await store.GetByGroupAsync("Root"));
        Assert.Same(setting, await store.FindAsync("Nested:Value"));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Configuration_finds_root_settings_and_preserves_implicit_groups_and_legacy_getters()
    {
        using var host = Create(
            c => c.ConfigureGroup("Implicit", g => g.Setting<int>("Extra", 2)),
            c => c.ConfigureSetting("Root", s => s.Description("Root description")),
            c =>
            {
                var root = SettingDefinition.Create("Root", 1);
                root.GroupName = "Implicit";
                c.Settings(root);
                Assert.Same(root, c.GetRootSetting("Root"));
                c.Group("Explicit", g => g.Setting<bool>("Grouped", true));
                Assert.NotNull(c.GetGroup("Explicit"));
                Assert.Null(c.GetRootSetting("Grouped"));
            });
        var store = host.GetRequiredService<ISettingDefinitionStore>();
        Assert.Equal("Root description", (await store.FindAsync("Root"))!.Description);
        Assert.Equal(2, (await store.GetByGroupAsync("Implicit")).Count);
        Assert.Equal(2, (await store.GetGroupsAsync()).Count);
    }

    [Fact]
    public async Task Existing_grouped_settings_can_use_localizable_titles_and_configure_options()
    {
        var title = LocalizableString.Create<Resource>("Mode");
        using var host = Create(
            c => c.ConfigureSetting("Mode", s => s.DisplayName(title).Description(title)
                .SingleOption(o => o.Add("basic").Add("advanced"))),
            c => c.Group("General", g => g.Setting("Mode", "basic")));
        var setting = await host.GetRequiredService<ISettingDefinitionStore>().FindAsync("Mode");
        Assert.NotNull(setting);
        Assert.Same(title, setting.LocalizableDisplayName);
        Assert.Same(title, setting.LocalizableDescription);
        Assert.Null(setting.DisplayName);
        Assert.Null(setting.Description);
        Assert.Equal(2, setting.Options!.Items.Count);
    }

    [Theory]
    [InlineData("public")]
    [InlineData("editable")]
    [InlineData("default")]
    public async Task Secret_constraints_are_validated_after_configuration(string invalid)
    {
        using var host = Create(
            c => c.Group("General", g => g.Setting<string>("Secret",
                invalid == "default" ? "plaintext" : null)),
            c => c.ConfigureSetting("Secret", s =>
            {
                s.Encrypt();
                if (invalid == "public") s.ExposeToClient();
                if (invalid == "editable") s.UserEditable();
            }));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<ISettingDefinitionStore>().GetGroupsAsync());
        Assert.Contains("Encrypted setting 'Secret'", error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Missing_targets_fail_instead_of_being_created(bool group)
    {
        using var host = Create(c =>
        {
            if (group) c.ConfigureGroup("Missing", _ => { });
            else c.ConfigureSetting("Missing", _ => { });
        });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<ISettingDefinitionStore>().GetAllAsync());
        Assert.Contains("Missing", error.Message);
    }

    [Fact]
    public async Task Duplicate_setting_added_by_group_configuration_is_rejected()
    {
        using var host = Create(c => c.Setting("Value", 1),
            c => c.Group("General", _ => { }),
            c => c.ConfigureGroup("General", g => g.Setting("Value", 2)));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<ISettingDefinitionStore>().GetAllAsync());
        Assert.Contains("Duplicate setting definition 'Value'", error.Message);
    }

    [Fact]
    public async Task Duplicate_nested_group_added_by_configuration_is_rejected()
    {
        using var host = Create(c =>
        {
            c.Group("Root", g => g.Group("Child", _ => { }));
            c.ConfigureGroup("Root", g => g.Group("Child", _ => { }));
        });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<ISettingDefinitionStore>().GetGroupsAsync());
        Assert.Contains("Duplicate setting group 'Child'", error.Message);
    }

    [Fact]
    public async Task Parent_cycles_from_legacy_mutable_definitions_still_fail_validation()
    {
        using var host = Create(c =>
        {
            c.Group("Root", g => g.Group("Child", _ => { }));
            c.GetGroup("Root")!.ParentName = "Child";
            c.ConfigureSetting("Flag", s => s.DisplayName("Flag"));
            c.Setting("Flag", true);
        });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<ISettingDefinitionStore>().GetGroupsAsync());
        Assert.Contains("cycle", error.Message);
    }

    [Fact]
    public async Task Invalid_default_and_option_definitions_are_not_published()
    {
        using var host = Create(c => c.Setting("Mode", "basic"),
            c => c.ConfigureSetting("Mode", s => s.SingleOption(o => o.Add("advanced"))));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            host.GetRequiredService<ISettingDefinitionStore>().GetAllAsync());
    }

    [Fact]
    public async Task Callbacks_preserve_order_and_cannot_register_further_context_operations()
    {
        using var host = Create(c =>
        {
            c.Setting("Flag", true);
            c.ConfigureSetting("Flag", s => s.DisplayName("First"));
            c.ConfigureSetting("Flag", s => s.DisplayName("Second"));
        });
        Assert.Equal("Second", (await host.GetRequiredService<ISettingDefinitionStore>()
            .FindAsync("Flag"))!.DisplayName);
        using var invalid = Create(c =>
        {
            c.Group("Root", _ => { });
            c.ConfigureGroup("Root", _ => c.ConfigureSetting("Flag", _ => { }));
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            invalid.GetRequiredService<ISettingDefinitionStore>().GetGroupsAsync());
    }

    private sealed class LegacyContext : ISettingDefinitionContext
    {
        private readonly SettingDefinitionContext inner = new();
        public void Settings(params SettingDefinition[] definitions) => inner.Settings(definitions);
        public void Setting(SettingDefinition definition) => inner.Setting(definition);
        public SettingDefinitionBuilder Setting<T>(string name, T? defaultValue = default)
            => inner.Setting(name, defaultValue);
        public SettingGroupDefinitionBuilder Group(string name, Action<SettingGroupDefinitionBuilder> configure)
            => inner.Group(name, configure);
        public SettingDefinition? GetRootSetting(string name) => inner.GetRootSetting(name);
        public SettingGroupDefinition? GetGroup(string name) => inner.GetGroup(name);
    }

    [Fact]
    public void Legacy_contexts_need_not_implement_new_methods_and_new_arguments_are_validated()
    {
        ISettingDefinitionContext legacy = new LegacyContext();
        legacy.Setting("Flag", true);
        Assert.NotNull(legacy.GetRootSetting("Flag"));
        Assert.Throws<NotSupportedException>(() => legacy.ConfigureGroup("Root", _ => { }));
        Assert.Throws<NotSupportedException>(() => legacy.ConfigureSetting("Flag", _ => { }));
        var context = new SettingDefinitionContext();
        Assert.Throws<ArgumentException>(() => context.ConfigureGroup(" ", _ => { }));
        Assert.Throws<ArgumentException>(() => context.ConfigureSetting(" ", _ => { }));
        Assert.Throws<ArgumentNullException>(() => context.ConfigureGroup("Root", null!));
        Assert.Throws<ArgumentNullException>(() => context.ConfigureSetting("Flag", null!));
    }

    private sealed class Resource { }
}
