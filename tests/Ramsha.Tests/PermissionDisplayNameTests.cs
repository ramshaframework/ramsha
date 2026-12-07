using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Domain;

namespace Ramsha.Tests;

public class PermissionDisplayNameTests
{
    [Fact]
    public async Task Permission_group_parent_child_and_grandchild_labels_follow_each_requests_culture()
    {
        using var services = Services(localized: true);
        var app = services.GetRequiredService<PermissionsService>();
        var catalog = services.GetRequiredService<IPermissionDefinitionManager>();
        var group = await catalog.GetGroupAsync("LocalizedPermissions");
        var original = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var (culture, label) in new[] { ("ar", "الصلاحيات"), ("en", "Permissions"), ("ar", "الصلاحيات") })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                var definitions = await app.GetDefinitionsAsync();
                var editor = await app.GetEditorAsync("U", "alice");
                var editorGroup = Assert.Single(editor.Groups);
                Assert.Equal(label, editorGroup.DisplayName);
                Assert.Equal(label + " group help", editorGroup.Description);
                var editorParent = editorGroup.Permissions.Single(p => p.Name == "LocalizedPermissions.Read");
                Assert.Equal(label + " read", editorParent.DisplayName);
                Assert.Equal(label + " read help", editorParent.Description);
                Assert.Equal(label + " create help", Assert.Single(editorParent.Children).Description);
                Assert.DoesNotContain("LocalizableDescription", JsonSerializer.Serialize(editor));
                foreach (var (name, suffix) in new[] { ("LocalizedPermissions.Read", " read"),
                    ("LocalizedPermissions.Create", " create"), ("LocalizedPermissions.Batch", " batch") })
                {
                    var dto = Assert.Single(definitions, d => d.Name == name);
                    Assert.Equal(label + suffix, dto.DisplayName);
                    Assert.Equal(label + suffix + " help", dto.Description);
                    Assert.Equal(label + " group help", dto.GroupDescription);
                    Assert.Equal(label, dto.GroupDisplayName);
                    Assert.Equal("LocalizedPermissions", dto.GroupName);
                    Assert.Equal(new[] { "U" }, dto.Providers);
                }
                Assert.Equal("literal action", definitions.Single(d => d.Name == "LocalizedPermissions.Literal").DisplayName);
                Assert.Equal("literal help", definitions.Single(d => d.Name == "LocalizedPermissions.Literal").Description);
                Assert.Equal("PermissionLabels.MissingHelp", definitions.Single(d => d.Name == "LocalizedPermissions.Missing").Description);
                Assert.Equal("PermissionLabels.Missing", definitions.Single(d => d.Name == "LocalizedPermissions.Missing").DisplayName);
                var json = JsonSerializer.Serialize(definitions);
                Assert.DoesNotContain("LocalizableDisplayName", json);
                Assert.DoesNotContain("LocalizableDescription", json);
                Assert.DoesNotContain("ResourceType", json);
            }
            Assert.Same(group, await catalog.GetGroupAsync("LocalizedPermissions"));
            Assert.Null(group!.DisplayName);
            Assert.IsType<LocalizableString>(group.LocalizableDisplayName);
            Assert.Empty((await catalog.GetPermissionAsync("LocalizedPermissions.Read"))!.Providers);
            Assert.Null((await catalog.GetPermissionAsync("LocalizedPermissions.Read"))!.Description);
            Assert.NotNull((await catalog.GetPermissionAsync("LocalizedPermissions.Read"))!.LocalizableDescription);
            Assert.Null(group.Description); Assert.NotNull(group.LocalizableDescription);
            Assert.Null((await catalog.GetPermissionAsync("LocalizedPermissions.Read"))!.DisplayName);
        }
        finally { CultureInfo.CurrentUICulture = original; }
    }

    [Fact]
    public async Task Non_localized_hosts_keep_plain_labels_and_use_keys_for_deferred_labels()
    {
        using var services = Services(localized: false);
        var definitions = await services.GetRequiredService<PermissionsService>().GetDefinitionsAsync();
        var item = definitions.Single(d => d.Name == "LocalizedPermissions.Read");
        Assert.Equal("PermissionLabels.Read", item.DisplayName);
        Assert.Equal("PermissionLabels.Group", item.GroupDisplayName);
        Assert.Equal("PermissionLabels.ReadHelp", item.Description);
        Assert.Equal("PermissionLabels.GroupHelp", item.GroupDescription);
        Assert.Equal("literal action", definitions.Single(d => d.Name == "LocalizedPermissions.Literal").DisplayName);
        Assert.Equal("literal help", definitions.Single(d => d.Name == "LocalizedPermissions.Literal").Description);
        Assert.Equal("PermissionLabels.MissingHelp", definitions.Single(d => d.Name == "LocalizedPermissions.Missing").Description);
        // Manual construction uses the same configured authorization and localization services.
        var direct = new PermissionsService(services.GetRequiredService<IPermissionManager>(),
            services.GetRequiredService<IPermissionDefinitionManager>(), services.GetRequiredService<PermissionProviderResolversManager>(), services);
        Assert.Equal("PermissionLabels.Read", (await direct.GetDefinitionsAsync()).Single(d => d.Name == item.Name).DisplayName);
        Assert.Equal("PermissionLabels.ReadHelp", (await direct.GetDefinitionsAsync()).Single(d => d.Name == item.Name).Description);
    }

    [Fact]
    public void Builders_switch_between_literal_and_localizable_labels_without_changing_existing_child_api()
    {
        var text = LocalizableString.Create<LabelsResource>("PermissionLabels.Group");
        var group = new PermissionGroupDefinition { Name = "G" };
        var builder = new PermissionGroupBuilder(group);
        builder.DisplayName("literal").DisplayName(text);
        Assert.Null(group.DisplayName); Assert.Same(text, group.LocalizableDisplayName);
        builder.DisplayName("new literal");
        Assert.Equal("new literal", group.DisplayName); Assert.Null(group.LocalizableDisplayName);
        var permission = builder.Permission("P");
        permission.DisplayName(text).DisplayName("plain permission");
        var model = Assert.Single(group.Permissions);
        Assert.Equal("plain permission", model.DisplayName); Assert.Null(model.LocalizableDisplayName);
        permission.DisplayName(text).Children(children =>
        {
            PermissionDefinition legacy = children.Add("Old", "old description");
            Assert.Equal("G", legacy.GroupName);
            children.Permission("New").DisplayName(text);
        });
        Assert.Null(model.DisplayName); Assert.Same(text, model.LocalizableDisplayName);
        Assert.Equal(2, model.Children.Count);
    }

    [Fact]
    public void Description_builders_switch_modes_and_keep_legacy_description_arguments()
    {
        var text = LocalizableString.Create<LabelsResource>("PermissionLabels.GroupHelp");
        var group = new PermissionGroupDefinition { Name = "G" };
        var builder = new PermissionGroupBuilder(group);
        builder.Description("plain").Description(text);
        Assert.Null(group.Description); Assert.Same(text, group.LocalizableDescription);
        builder.Description("new plain");
        Assert.Equal("new plain", group.Description); Assert.Null(group.LocalizableDescription);
        Assert.Throws<ArgumentNullException>(() => builder.Description((ILocalizableString)null!));
        var permission = builder.Permission("P", "legacy description");
        var model = Assert.Single(group.Permissions);
        Assert.Equal("legacy description", model.Description);
        permission.Description(text).Description("literal permission help");
        Assert.Equal("literal permission help", model.Description); Assert.Null(model.LocalizableDescription);
        permission.Description(text);
        Assert.Null(model.Description); Assert.Same(text, model.LocalizableDescription);
        Assert.Throws<ArgumentNullException>(() => permission.Description((ILocalizableString)null!));
        permission.Children(children =>
        {
            Assert.Equal("legacy child description", children.Add("Old", "legacy child description").Description);
            children.Permission("New").Description(text);
        });
        Assert.Same(text, model.Children.Single(c => c.Name == "New").LocalizableDescription);
    }

    private static ServiceProvider Services(bool localized)
    {
        var options = new RamshaPermissionOptions();
        options.DefinitionProviders.Add<Definitions>();
        options.ValueResolvers.Add<PermissionDefinitionTests.UserResolver>();
        var assignments = new Mock<IPermissionManager>();
        assignments.Setup(m => m.GetAllAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync([]);
        var services = new ServiceCollection().AllowPermissionManagementForTests()
            .AddSingleton<IOptions<RamshaPermissionOptions>>(Options.Create(options))
            .AddSingleton<Definitions>()
            .AddSingleton<PermissionDefinitionTests.UserResolver>()
            .AddSingleton<IPermissionDefinitionStore, InMemoryPermissionDefinitionStore>()
            .AddSingleton<IPermissionDefinitionManager, PermissionDefinitionManager>()
            .AddSingleton<PermissionProviderResolversManager>()
            .AddSingleton(assignments.Object)
            .AddTransient<PermissionsService>();
        if (localized)
        {
            var loader = new Mock<IRamshaResourcesLoader>();
            loader.Setup(l => l.LoadAsync(It.IsAny<ResourceDefinition>(), It.IsAny<CultureInfo>(), true))
                .ReturnsAsync((ResourceDefinition resource, CultureInfo culture, bool parents) =>
                {
                    var label = culture.TwoLetterISOLanguageName == "ar" ? "الصلاحيات" : "Permissions";
                    return new Dictionary<string, string> { ["PermissionLabels.Group"] = label,
                        ["PermissionLabels.Read"] = label + " read", ["PermissionLabels.Create"] = label + " create",
                        ["PermissionLabels.Batch"] = label + " batch",
                        ["PermissionLabels.GroupHelp"] = label + " group help", ["PermissionLabels.ReadHelp"] = label + " read help",
                        ["PermissionLabels.CreateHelp"] = label + " create help", ["PermissionLabels.BatchHelp"] = label + " batch help" };
                });
            services.AddSingleton(loader.Object);
            services.Configure<RamshaLocalizationOptions>(o => o.Resources.Add<LabelsResource>());
            services.AddSingleton<IStringLocalizerFactory, RamshaStringLocalizerFactory>();
        }
        return services.BuildServiceProvider();
    }

    [ResourceName("PermissionLabels")]
    private class LabelsResource { }

    public class Definitions : IPermissionDefinitionProvider
    {
        public void Define(IPermissionDefinitionContext context)
        {
            context.Group("LocalizedPermissions", group =>
            {
                group.DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Group"))
                    .Description(LocalizableString.Create<LabelsResource>("PermissionLabels.GroupHelp"));
                group.Permission("LocalizedPermissions.Read", "Unchanged description")
                    .DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Read"))
                    .Description(LocalizableString.Create<LabelsResource>("PermissionLabels.ReadHelp"))
                    .Children(children => children.Permission("LocalizedPermissions.Create")
                        .DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Create"))
                        .Description(LocalizableString.Create<LabelsResource>("PermissionLabels.CreateHelp"))
                        .Children(grandchildren => grandchildren.Permission("LocalizedPermissions.Batch")
                            .DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Batch"))
                            .Description(LocalizableString.Create<LabelsResource>("PermissionLabels.BatchHelp"))));
                group.Permission("LocalizedPermissions.Literal", "literal help").DisplayName("literal action");
                group.Permission("LocalizedPermissions.Missing").DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Missing"))
                    .Description(LocalizableString.Create<LabelsResource>("PermissionLabels.MissingHelp"));
            });
        }
    }
}
