using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Tests;

public class PermissionDefinitionConfigurationTests
{
    private sealed class DefinitionProvider(Action<IPermissionDefinitionContext> define)
        : IPermissionDefinitionProvider
    {
        // Integration hosts conventionally discover fixtures from the loaded test assembly.
        public DefinitionProvider() : this(_ => { }) { }
        public void Define(IPermissionDefinitionContext context) => define(context);
    }

    private static ServiceProvider Create(params Action<IPermissionDefinitionContext>[] definitions)
    {
        var services = new ServiceCollection();
        services.AddOptions();
        // Composite preserves the requested provider order for the test.
        var providers = definitions.Select(d => new DefinitionProvider(d)).ToArray();
        services.AddSingleton<IPermissionDefinitionStore>(sp =>
        {
            // The normal store resolves provider types. Dispatch these test providers
            // through one registered composite so ordering is completely explicit.
            return new InMemoryPermissionDefinitionStore(sp,
                Microsoft.Extensions.Options.Options.Create(new RamshaPermissionOptions
                {
                    DefinitionProviders = { typeof(CompositeProvider) }
                }));
        });
        services.AddSingleton(new CompositeProvider(providers));
        return services.BuildServiceProvider();
    }

    private sealed class CompositeProvider(DefinitionProvider[] providers)
        : IPermissionDefinitionProvider
    {
        public CompositeProvider() : this([]) { }
        public void Define(IPermissionDefinitionContext context)
        {
            foreach (var provider in providers) provider.Define(context);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Group_configuration_extends_one_group_regardless_of_provider_order(bool extensionFirst)
    {
        Action<IPermissionDefinitionContext> original = c => c.Group("organization", g =>
            g.Permission("organization:companies").WithProviders(["U"]));
        Action<IPermissionDefinitionContext> extension = c => c.ConfigureGroup("organization", g =>
        {
            g.DisplayName("ERP Organization");
            g.Permission("organization:departments").Children(children =>
                children.Permission("organization:departments:create"));
        });
        using var host = Create(extensionFirst ? [extension, original] : [original, extension]);
        var store = host.GetRequiredService<IPermissionDefinitionStore>();
        var group = Assert.Single(await store.GetGroupsAsync());
        Assert.Equal("organization", group.Name);
        Assert.Equal("ERP Organization", group.DisplayName);
        Assert.Equal(2, group.Permissions.Count);
        var child = await store.GetPermissionAsync("organization:departments:create");
        Assert.NotNull(child);
        Assert.Equal("organization", child.GroupName);
        Assert.Equal(3, (await store.GetPermissionsAsync()).Count);
        Assert.Equal(new[] { "U" }, (await store.GetPermissionAsync("organization:companies"))!.Providers);
    }

    [Fact]
    public async Task Permission_configuration_targets_nested_and_new_children_and_runs_once()
    {
        var calls = 0;
        using var host = Create(
            c => c.ConfigurePermission("departments:create:approve", p =>
            {
                calls++;
                p.DisplayName("Approve").Description("Approval").WithProviders(["UC"]);
            }),
            c => c.ConfigurePermission("departments:create", p => p.Children(children =>
                children.Permission("departments:create:approve"))),
            c => c.ConfigureGroup("organization", g => g.Permission("departments").Children(children =>
                children.Permission("departments:create"))),
            c => c.Group("organization", _ => { }));
        var store = host.GetRequiredService<IPermissionDefinitionStore>();
        var permission = await store.GetPermissionAsync("departments:create:approve");
        Assert.NotNull(permission);
        Assert.Equal("Approve", permission.DisplayName);
        Assert.Equal("Approval", permission.Description);
        Assert.Equal(new[] { "UC" }, permission.Providers);
        Assert.Equal("organization", permission.GroupName);
        Assert.Empty((await store.GetPermissionAsync("departments:create"))!.Providers);
        Assert.Equal(3, (await store.GetPermissionsAsync()).Count);
        await store.GetGroupsAsync();
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Existing_fluent_API_and_localizable_configuration_remain_available()
    {
        var title = LocalizableString.Create<TestResource>("Title");
        using var host = Create(
            c => c.ConfigurePermission("items:create", p => p.DisplayName(title).Description(title)),
            c => c.Group("items", g => g.Permission("items").Children(children =>
            {
                // Original Add still returns the mutable definition, not a builder.
                var child = children.Add("items:create", "Original");
                child.Providers.Add("R");
            })));
        var permission = await host.GetRequiredService<IPermissionDefinitionStore>()
            .GetPermissionAsync("items:create");
        Assert.NotNull(permission);
        Assert.Same(title, permission.LocalizableDisplayName);
        Assert.Same(title, permission.LocalizableDescription);
        Assert.Null(permission.DisplayName);
        Assert.Null(permission.Description);
        Assert.Equal(new[] { "R" }, permission.Providers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Missing_configuration_target_fails_even_on_group_reads(bool groupTarget)
    {
        using var host = Create(c =>
        {
            if (groupTarget) c.ConfigureGroup("missing", _ => { });
            else c.ConfigurePermission("missing", _ => { });
        });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<IPermissionDefinitionStore>().GetGroupsAsync());
        Assert.Contains("missing", error.Message);
        Assert.Contains("configure", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Repeated_provider_types_execute_once_without_hiding_distinct_duplicate_definitions()
    {
        var options = new RamshaPermissionOptions();
        options.DefinitionProviders.Add<CompositeProvider>();
        options.DefinitionProviders.Add<CompositeProvider>();
        using var services = new ServiceCollection()
            .AddSingleton(new CompositeProvider([new DefinitionProvider(c => c.Group("items", g => g.Permission("items")))]))
            .BuildServiceProvider();
        var store = new InMemoryPermissionDefinitionStore(services, Microsoft.Extensions.Options.Options.Create(options));
        Assert.Single(await store.GetPermissionsAsync());
    }

    [Fact]
    public async Task Duplicate_groups_are_not_silently_merged()
    {
        using var host = Create(c => c.Group("organization", _ => { }),
            c => c.Group("organization", _ => { }));
        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            host.GetRequiredService<IPermissionDefinitionStore>().GetGroupsAsync());
        Assert.Contains("organization", error.Message);
        Assert.Contains("ConfigureGroup", error.Message);
    }

    [Fact]
    public async Task Duplicate_permissions_added_by_configuration_fail_before_publishing_groups()
    {
        using var host = Create(c => c.Group("organization", g => g.Permission("companies")),
            c => c.ConfigureGroup("organization", g => g.Permission("companies")));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<IPermissionDefinitionStore>().GetGroupsAsync());
        Assert.Contains("companies", error.Message);
        Assert.Contains("ConfigurePermission", error.Message);
    }

    [Fact]
    public async Task Configuration_keeps_callback_order_for_the_same_existing_target()
    {
        using var host = Create(c =>
        {
            c.ConfigurePermission("items", p => p.DisplayName("First"));
            c.ConfigurePermission("items", p => p.DisplayName("Second"));
            c.Group("items", g => g.Permission("items"));
        });
        Assert.Equal("Second", (await host.GetRequiredService<IPermissionDefinitionStore>()
            .GetPermissionAsync("items"))!.DisplayName);
    }

    [Fact]
    public async Task Reentrant_configuration_registration_fails_instead_of_modifying_the_active_queue()
    {
        using var host = Create(c =>
        {
            c.Group("items", _ => { });
            c.ConfigureGroup("items", _ => c.ConfigurePermission("items", _ => { }));
        });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<IPermissionDefinitionStore>().GetGroupsAsync());
        Assert.Contains("during provider Define", error.Message);
    }

    [Fact]
    public async Task Cycles_created_through_the_legacy_mutable_child_API_are_reported()
    {
        using var host = Create(c => c.Group("items", g => g.Permission("items").Children(children =>
        {
            var child = children.Add("items:child");
            child.Children.Add(child);
        })));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.GetRequiredService<IPermissionDefinitionStore>().GetGroupsAsync());
        Assert.Contains("Cycle", error.Message);
    }

    [Fact]
    public void Configuration_arguments_are_validated_when_registered()
    {
        var context = new PermissionDefinitionContext();
        Assert.Throws<ArgumentException>(() => context.ConfigureGroup(" ", _ => { }));
        Assert.Throws<ArgumentException>(() => context.ConfigurePermission(" ", _ => { }));
        Assert.Throws<ArgumentNullException>(() => context.ConfigureGroup("items", null!));
        Assert.Throws<ArgumentNullException>(() => context.ConfigurePermission("items", null!));
    }

    // Existing custom contexts need not implement the new optional operations.
    private sealed class LegacyContext : IPermissionDefinitionContext
    {
        public void Group(string name, Action<PermissionGroupBuilder> configure) { }
    }

    [Fact]
    public void Legacy_context_implementations_remain_source_compatible_and_fail_explicitly_for_new_operations()
    {
        IPermissionDefinitionContext context = new LegacyContext();
        context.Group("items", _ => { });
        Assert.Throws<NotSupportedException>(() => context.ConfigureGroup("items", _ => { }));
        Assert.Throws<NotSupportedException>(() => context.ConfigurePermission("items", _ => { }));
    }

    private sealed class TestResource { }
}
