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
                foreach (var (name, suffix) in new[] { ("LocalizedPermissions.Read", " read"),
                    ("LocalizedPermissions.Create", " create"), ("LocalizedPermissions.Batch", " batch") })
                {
                    var dto = Assert.Single(definitions, d => d.Name == name);
                    Assert.Equal(label + suffix, dto.DisplayName);
                    Assert.Equal(label, dto.GroupDisplayName);
                    Assert.Equal("LocalizedPermissions", dto.GroupName);
                    Assert.Equal(new[] { "U" }, dto.Providers);
                }
                Assert.Equal("literal action", definitions.Single(d => d.Name == "LocalizedPermissions.Literal").DisplayName);
                Assert.Equal("PermissionLabels.Missing", definitions.Single(d => d.Name == "LocalizedPermissions.Missing").DisplayName);
                var json = JsonSerializer.Serialize(definitions);
                Assert.DoesNotContain("LocalizableDisplayName", json);
                Assert.DoesNotContain("ResourceType", json);
            }
            Assert.Same(group, await catalog.GetGroupAsync("LocalizedPermissions"));
            Assert.Null(group!.DisplayName);
            Assert.IsType<LocalizableString>(group.LocalizableDisplayName);
            Assert.Empty((await catalog.GetPermissionAsync("LocalizedPermissions.Read"))!.Providers);
            Assert.Equal("Unchanged description", (await catalog.GetPermissionAsync("LocalizedPermissions.Read"))!.Description);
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
        Assert.Equal("literal action", definitions.Single(d => d.Name == "LocalizedPermissions.Literal").DisplayName);
        // Existing three-argument manual construction remains usable without property injection.
        var direct = new PermissionsService(services.GetRequiredService<IPermissionManager>(),
            services.GetRequiredService<IPermissionDefinitionManager>(), services.GetRequiredService<PermissionProviderResolversManager>());
        Assert.Equal("PermissionLabels.Read", (await direct.GetDefinitionsAsync()).Single(d => d.Name == item.Name).DisplayName);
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

    private static ServiceProvider Services(bool localized)
    {
        var options = new RamshaPermissionOptions();
        options.DefinitionProviders.Add<Definitions>();
        options.ValueResolvers.Add<PermissionDefinitionTests.UserResolver>();
        var services = new ServiceCollection()
            .AddSingleton<IOptions<RamshaPermissionOptions>>(Options.Create(options))
            .AddSingleton<Definitions>()
            .AddSingleton<PermissionDefinitionTests.UserResolver>()
            .AddSingleton<IPermissionDefinitionStore, InMemoryPermissionDefinitionStore>()
            .AddSingleton<IPermissionDefinitionManager, PermissionDefinitionManager>()
            .AddSingleton<PermissionProviderResolversManager>()
            .AddSingleton(Mock.Of<IPermissionManager>())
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
                        ["PermissionLabels.Batch"] = label + " batch" };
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
                group.DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Group"));
                group.Permission("LocalizedPermissions.Read", "Unchanged description")
                    .DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Read"))
                    .Children(children => children.Permission("LocalizedPermissions.Create")
                        .DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Create"))
                        .Children(grandchildren => grandchildren.Permission("LocalizedPermissions.Batch")
                            .DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Batch"))));
                group.Permission("LocalizedPermissions.Literal").DisplayName("literal action");
                group.Permission("LocalizedPermissions.Missing").DisplayName(LocalizableString.Create<LabelsResource>("PermissionLabels.Missing"));
            });
        }
    }
}
