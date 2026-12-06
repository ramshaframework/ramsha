using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;
using Ramsha.Security.Claims;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Tests;

public class SettingsDisplayNameTests
{
    [Fact]
    public async Task Cached_definitions_localize_per_call_without_mutation_and_keep_plain_names()
    {
        using var services = Services();
        var catalog = services.GetRequiredService<ISettingDefinitionStore>();
        var cached = await catalog.FindGroupAsync("Names");
        Assert.NotNull(cached!.LocalizableDisplayName);
        var app = services.GetRequiredService<ISettingsService>();
        var original = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var (culture, label) in new[] { ("ar", "الإعدادات"), ("en", "Settings"), ("ar", "الإعدادات") })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                var groups = await app.GetGroupsAsync("G", null);
                Assert.Equal(label, groups.Single(g => g.Name == "Names").DisplayName);
                Assert.Equal(label + " child", groups.Single(g => g.Name == "Names.Child").DisplayName);
                Assert.Equal("Plain group", groups.Single(g => g.Name == "Plain").DisplayName);
                var definitions = await app.GetDefinitionsAsync("Names", "G", null, true);
                Assert.Equal(label + " value", definitions.Single(d => d.Name == "Names.Value").DisplayName);
                Assert.Equal("Names.Missing", definitions.Single(d => d.Name == "Names.Other").DisplayName);
                Assert.Equal("plain value", Assert.Single(await app.GetDefinitionsAsync("Plain", "G", null)).DisplayName);
                // The HTTP DTO contains text, not deferred objects, resource type names or CLR metadata.
                var json = JsonSerializer.Serialize(groups);
                Assert.DoesNotContain("LocalizableDisplayName", json);
                Assert.DoesNotContain("ResourceType", json);
            }
            Assert.Same(cached, await catalog.FindGroupAsync("Names"));
            Assert.Null(cached.DisplayName);
            Assert.Equal("Names.Group", Assert.IsType<LocalizableString>(cached.LocalizableDisplayName).Name);
        }
        finally { CultureInfo.CurrentUICulture = original; }
    }

    [Fact]
    public void Deferred_text_falls_back_to_key_without_localization_and_builders_support_switching_modes()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var text = LocalizableString.Create<NamesResource>("Names.Group");
        Assert.Equal("Names.Group", text.Localize(services));
        Assert.Throws<ArgumentException>(() => LocalizableString.Create<NamesResource>(" "));
        var group = new SettingGroupDefinition("Group");
        var builder = new SettingGroupDefinitionBuilder(group);
        builder.DisplayName("Plain").DisplayName(text);
        Assert.Null(group.DisplayName); Assert.Same(text, group.LocalizableDisplayName);
        builder.DisplayName("New plain");
        Assert.Equal("New plain", group.DisplayName); Assert.Null(group.LocalizableDisplayName);
        var definition = SettingDefinition.Create("Value", true);
        var setting = new SettingDefinitionBuilder(definition);
        setting.DisplayName(text).DisplayName("Plain value");
        Assert.Equal("Plain value", definition.DisplayName); Assert.Null(definition.LocalizableDisplayName);
        setting.DisplayName(text);
        Assert.Null(definition.DisplayName); Assert.Same(text, definition.LocalizableDisplayName);
    }

    private static ServiceProvider Services()
    {
        var definitions = new Mock<ISettingDefinitionProvider>();
        definitions.Setup(d => d.Define(It.IsAny<ISettingDefinitionContext>())).Callback<ISettingDefinitionContext>(context =>
        {
            context.Group("Names", group =>
            {
                group.DisplayName(LocalizableString.Create<NamesResource>("Names.Group"));
                group.Setting("Names.Value", true).DisplayName(LocalizableString.Create<NamesResource>("Names.Value"));
                group.Group("Names.Child", child =>
                {
                    child.DisplayName(LocalizableString.Create<NamesResource>("Names.Child"));
                    child.Setting("Names.Other", 1).DisplayName(LocalizableString.Create<NamesResource>("Names.Missing"));
                });
            });
            context.Group("Plain", group =>
            {
                group.DisplayName("Plain group");
                group.Setting("Plain.Value", 1).DisplayName("plain value");
            });
        });
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSettingsServices();
        services.AddSingleton(definitions.Object);
        services.Configure<RamshaSettingsOptions>(o => { o.DefinitionProviders.Clear(); o.DefinitionProviders.Add<ISettingDefinitionProvider>(); });
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(SettingsAuthorizationPolicies.ManagementClaim, "true") }, "test"));
        var accessor = new Mock<IPrincipalAccessor>(); accessor.SetupGet(p => p.Principal).Returns(principal);
        services.AddSingleton(accessor.Object);
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddSingleton(Mock.Of<ISettingManager>());
        services.AddSingleton(Mock.Of<ISettingManagerStore>());
        services.AddTransient<GlobalSettingManagerResolver>();
        services.Configure<SettingsManagementOptions>(o => o.ManagerResolvers.Add<GlobalSettingManagerResolver>());
        services.AddAuthorization(SettingsAuthorizationPolicies.Configure);
        services.AddTransient<ISettingsService, SettingsService>();
        // Real Ramsha localizer/factory, with a deterministic resource loader (no database dependency).
        var loader = new Mock<IRamshaResourcesLoader>();
        loader.Setup(l => l.LoadAsync(It.IsAny<ResourceDefinition>(), It.IsAny<CultureInfo>(), true))
            .ReturnsAsync((ResourceDefinition resource, CultureInfo culture, bool includeParents) =>
            {
                var label = culture.TwoLetterISOLanguageName == "ar" ? "الإعدادات" : "Settings";
                return new Dictionary<string, string> { ["Names.Group"] = label, ["Names.Child"] = label + " child", ["Names.Value"] = label + " value" };
            });
        services.AddSingleton(loader.Object);
        services.Configure<RamshaLocalizationOptions>(o => o.Resources.Add<NamesResource>());
        services.AddSingleton<IStringLocalizerFactory, RamshaStringLocalizerFactory>();
        return services.BuildServiceProvider();
    }

    [ResourceName("SettingNames")]
    private class NamesResource { }
}
