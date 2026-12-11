using Ramsha.SettingsManagement.Shared;
using Ramsha.Permissions.Shared;
using Ramsha.Organization.Shared;
using Ramsha.Translations.Shared;
using Ramsha.Identity.Shared;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Caching;
using Ramsha.Identity.Contracts;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Contracts;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.Translations.Contracts;

namespace Ramsha.Tests;

public sealed class BuiltInModuleLocalizationTests
{
    private static readonly (Type Server, Type Ui, string Folder, string Key)[] Modules =
    [
        (typeof(RamshaIdentityResource), typeof(RamshaIdentityUiResource), "Identity", "roles.isDefault"),
        (typeof(RamshaTranslationsResource), typeof(RamshaTranslationsUiResource), "Translations", "translations.title"),
        (typeof(RamshaOrganizationResource), typeof(RamshaOrganizationUiResource), "Organization", "companies.title"),
        (typeof(RamshaPermissionsResource), typeof(RamshaPermissionsUiResource), "Permissions", "permissions.page.title"),
        (typeof(RamshaSettingsManagementResource), typeof(RamshaSettingsManagementUiResource), "SettingsManagement", "settings.title")
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Shared_owns_both_resources_and_contracts_only_activates_them_transitively(bool contracts)
    {
        await using var app = CreateBuilder(contracts: contracts).Build();
        var options = app.Services.GetRequiredService<IOptions<RamshaLocalizationOptions>>().Value;
        var loader = app.Services.GetRequiredService<IRamshaResourcesLoader>();
        foreach (var (serverType, uiType, folder, key) in Modules)
        {
            Assert.Equal($"Ramsha.{folder}.Shared", serverType.Assembly.GetName().Name);
            Assert.Equal(serverType.Assembly, uiType.Assembly);
            Assert.DoesNotContain(serverType.Assembly.GetReferencedAssemblies(), a => a.Name == $"Ramsha.{folder}.Contracts");
            var server = options.Resources.Get(ResourceNameAttribute.GetName(serverType));
            var ui = options.Resources.Get(ResourceNameAttribute.GetName(uiType));
            Assert.False(server.IsClient); Assert.Equal(new[] { "Ramsha" }, server.Extends);
            Assert.True(ui.IsClient); Assert.Empty(ui.Extends);
            Assert.False(serverType.IsSealed); Assert.False(uiType.IsSealed);
            Assert.Equal(new[] { "Ramsha", server.Name }, options.Resources.GetHierarchy(server).Select(r => r.Name));
            foreach (var (type, suffix) in new[] { (serverType, ""), (uiType, "Ui") })
            {
                var assembly = type.Assembly;
                Dictionary<string, string> Read(string culture)
                {
                    using var stream = assembly.GetManifestResourceStream($"Ramsha.{folder}.Shared.Resources.{folder}{suffix}.{culture}.json");
                    Assert.NotNull(stream);
                    return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
                }
                var english = Read("en"); var arabic = Read("ar");
                Assert.NotEmpty(english); Assert.Equal(english.Keys.Order(), arabic.Keys.Order());
                foreach (var name in english.Keys)
                {
                    Assert.False(string.IsNullOrWhiteSpace(arabic[name]));
                    Assert.Equal(Regex.Matches(english[name], @"\{\{[^{}]+\}\}|\{\d+[^{}]*\}").Select(m => m.Value).Order(),
                        Regex.Matches(arabic[name], @"\{\{[^{}]+\}\}|\{\d+[^{}]*\}").Select(m => m.Value).Order());
                }
            }
            var privateValues = await loader.LoadAsync(server, CultureInfo.GetCultureInfo("ar-YE"), true);
            Assert.Contains(RamshaErrorsCodes.FORBIDDEN, privateValues.Keys);
            var englishUi = await loader.LoadAsync(ui, CultureInfo.GetCultureInfo("en-US"), true);
            var arabicUi = await loader.LoadAsync(ui, CultureInfo.GetCultureInfo("ar-YE"), true);
            Assert.NotEqual(englishUi[key], arabicUi[key]);
            Assert.DoesNotContain(RamshaErrorsCodes.FORBIDDEN, englishUi.Keys);
        }
        // Shared-only and Contracts composition must not enable implementations.
        Assert.Null(app.Services.GetService<IPermissionsService>());
        Assert.Null(app.Services.GetService<ITranslationsService>());
        Assert.Null(app.Services.GetService<ISettingsService>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Application_extensions_inherit_and_override_without_changing_base_resources_or_client_classification(bool configureFirst)
    {
        var root = Path.Combine(Path.GetTempPath(), "ramsha-module-localization-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "en.json"), "{\"roles.isDefault\":\"ERP default role\",\"app.only\":\"ERP\"}");
            var builder = CreateBuilder(configureFirst ? s => Configure(s, root) : null);
            if (!configureFirst) Configure(builder.Services, root);
            await using var app = builder.Build();
            var definitions = app.Services.GetRequiredService<IOptions<RamshaLocalizationOptions>>().Value.Resources;
            var loader = app.Services.GetRequiredService<IRamshaResourcesLoader>();
            var server = await loader.LoadAsync(definitions.Get<AppIdentityResource>(), CultureInfo.GetCultureInfo("en"), true);
            Assert.Contains("Identity:Roles:SystemRoleProtected", server.Keys);
            Assert.Contains(RamshaErrorsCodes.FORBIDDEN, server.Keys);
            Assert.False(definitions.Get<AppIdentityResource>().IsClient);
            var ui = await loader.LoadAsync(definitions.Get<AppIdentityUiResource>(), CultureInfo.GetCultureInfo("en"), true);
            Assert.Equal("ERP default role", ui["roles.isDefault"]);
            Assert.Contains("roles.isSystem", ui.Keys); Assert.DoesNotContain("Identity:Roles:SystemRoleProtected", ui.Keys);
            Assert.Equal("Default role for new users", (await loader.LoadAsync(definitions.Get<RamshaIdentityUiResource>(), CultureInfo.GetCultureInfo("en"), true))["roles.isDefault"]);
            Assert.True(definitions.Get<AppIdentityUiResource>().IsClient);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task Public_localization_delivers_ui_only_and_retains_placeholder_text_without_a_translation_database()
    {
        var builder = CreateBuilder(mvc: true); builder.WebHost.UseTestServer();
        await using var app = builder.Build(); app.MapControllers(); await app.StartAsync();
        using var client = app.GetTestClient();
        using var response = await client.GetAsync("/api/localization?cultureName=en");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var resources = json.RootElement.GetProperty("resources");
        foreach (var (server, ui, _, key) in Modules)
        {
            Assert.False(resources.TryGetProperty(ResourceNameAttribute.GetName(server), out _));
            Assert.True(resources.TryGetProperty(ResourceNameAttribute.GetName(ui), out var value));
            Assert.True(value.GetProperty("texts").TryGetProperty(key, out _));
            using var denied = await client.GetAsync($"/api/localization/resources/en/{ResourceNameAttribute.GetName(server)}");
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        }
        Assert.Equal("Saved {{count}} permission change(s).", resources.GetProperty("RamshaPermissionsUi").GetProperty("texts").GetProperty("permissions.toasts.saved").GetString());
        Assert.DoesNotContain("Identity:Roles:SystemRoleProtected", json.RootElement.GetRawText());
    }

    private static WebApplicationBuilder CreateBuilder(Action<IServiceCollection>? before = null, bool mvc = false, bool contracts = true)
    {
        var builder = WebApplication.CreateBuilder(); before?.Invoke(builder.Services);
        builder.Services.AddRamsha(r =>
        {
            if (contracts)
                r.AddModule<IdentityContractsModule>().AddModule<TranslationsContractsModule>()
                    .AddModule<OrganizationContractsModule>().AddModule<PermissionsContractsModule>().AddModule<SettingsManagementContractsModule>();
            else
                r.AddModule<IdentitySharedModule>().AddModule<TranslationsSharedModule>()
                    .AddModule<OrganizationSharedModule>().AddModule<PermissionsSharedModule>().AddModule<SettingsManagementSharedModule>();
            if (mvc) r.AddModule<AspNetCoreMvcModule>();
        });
        var cache = new Mock<IRamshaCache>();
        cache.Setup(c => c.GetOrCreateAsync(It.IsAny<string>(), It.IsAny<Func<CancellationToken, ValueTask<Dictionary<string, string>>>>(),
                It.IsAny<RamshaCacheEntryOptions>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Func<CancellationToken, ValueTask<Dictionary<string, string>>> factory,
                RamshaCacheEntryOptions? _, IEnumerable<string>? _, CancellationToken ct) => factory(ct));
        builder.Services.AddSingleton(cache.Object);
        return builder;
    }
    private static void Configure(IServiceCollection services, string root) => services.Configure<RamshaLocalizationOptions>(o =>
    {
        o.Resources.Add<AppIdentityResource>().Extend<RamshaIdentityResource>();
        o.Resources.Add<AppIdentityUiResource>().Extend<RamshaIdentityUiResource>().ExposeToClient().SetPath(root);
    });
    [ResourceName("AppIdentity")] private sealed class AppIdentityResource;
    [ResourceName("AppIdentityUi")] private sealed class AppIdentityUiResource;
}
