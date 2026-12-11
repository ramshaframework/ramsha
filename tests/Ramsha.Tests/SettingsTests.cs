using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Ramsha.AspNetCore.Mvc;
using Ramsha.SettingsManagement;
using Ramsha.SettingsManagement.Api;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.EntityFrameworkCore;
using Ramsha.Security.Claims;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.AspNetCore;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Persistence;
using Ramsha.UnitOfWork;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    [Fact]
    public void Protection_is_owned_by_the_AspNetCore_layer_not_domain_api_or_persistence()
    {
        Assert.DoesNotContain(typeof(ISettingValueProtector).Assembly.GetReferencedAssemblies(),
            assembly => assembly.Name?.StartsWith("Microsoft.AspNetCore.DataProtection", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(typeof(EFSettingRepository).Assembly.GetReferencedAssemblies(),
            assembly => assembly.Name?.StartsWith("Microsoft.AspNetCore.DataProtection", StringComparison.Ordinal) == true);
        Assert.Equal(typeof(SettingsManagementAspNetCoreModule).Assembly, typeof(SettingValueProtector).Assembly);
        var integrationReferences = typeof(SettingsManagementAspNetCoreModule).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Assert.Contains("Ramsha.SettingsManagement.Domain", integrationReferences);
        Assert.Contains("Ramsha.AspNetCore", integrationReferences);
        Assert.DoesNotContain("Ramsha.AspNetCore.Mvc", integrationReferences);
        Assert.DoesNotContain("Ramsha.SettingsManagement.Api", integrationReferences);
        Assert.DoesNotContain("Ramsha.SettingsManagement.Persistence", integrationReferences);
        Assert.DoesNotContain(typeof(SettingsController).Assembly.GetReferencedAssemblies(),
            assembly => assembly.Name == typeof(ISettingValueProtector).Assembly.GetName().Name);
        var services = new ServiceCollection();
        services.AddSettingsManagementDomainServices();
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IDataProtectionProvider));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(ISettingValueProtector));
        services.AddSettingsManagementPersistenceServices();
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IDataProtectionProvider));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(ISettingValueProtector));
        services.AddSettingsManagementAspNetCoreServices();
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IDataProtectionProvider));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(ISettingValueProtector)
            && descriptor.ImplementationType == typeof(SettingValueProtector));
    }

    [Fact]
    public async Task Legacy_custom_management_resolvers_keep_their_typed_read_path()
    {
        var definition = SettingDefinition.Create("Legacy", 3);
        var definitions = new Mock<ISettingDefinitionStore>();
        definitions.Setup(d => d.FindAsync("Legacy")).ReturnsAsync(definition);
        var resolver = new Mock<ISettingManagerResolver>();
        resolver.Setup(r => r.GetProviderName()).Returns("X");
        resolver.Setup(r => r.NormalizeProviderKey(It.IsAny<string>())).Returns((string key) => key);
        resolver.Setup(r => r.GetValueAsync(definition, "key")).ReturnsAsync(System.Text.Json.Nodes.JsonValue.Create(7));
        resolver.Setup(r => r.GetValueAsync<int>(definition, "key")).ReturnsAsync(7);
        using var services = new ServiceCollection().AddSingleton(resolver.Object).BuildServiceProvider();
        var options = new SettingsManagementOptions();
        options.ManagerResolvers.Add(typeof(ISettingManagerResolver));
        var manager = new SettingManager(definitions.Object, Mock.Of<ISettingManagerStore>(), Options.Create(options), services);
        Assert.Equal(7, await manager.GetValueAsync<int>("Legacy", "X", "key"));
        resolver.Verify(r => r.GetValueAsync<int>(definition, "key"), Times.Once);
    }

    [Fact]
    public async Task Root_group_definitions_and_value_types_are_supported()
    {
        var services = new ServiceCollection().AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSettingsServices();
        services.AddTransient<Definitions>();
        services.Configure<RamshaSettingsOptions>(o => { o.DefinitionProviders.Clear(); o.DefinitionProviders.Add<Definitions>(); });
        using var provider = services.BuildServiceProvider();
        var store = provider.GetRequiredService<ISettingDefinitionStore>();
        Assert.Equal(3, (await store.GetAllAsync()).Count);
        Assert.NotNull(await store.FindAsync("Root"));
        Assert.True(await provider.GetRequiredService<ISettingResolver>().ResolveAsync<bool>("Enabled"));
        Assert.Equal(25, await provider.GetRequiredService<ISettingResolver>().ResolveAsync<int>("Limit"));
    }

    public class Definitions : ISettingDefinitionProvider
    {
        public void Define(ISettingDefinitionContext context)
        {
            context.Setting("Root", "root");
            context.Group("General", group =>
            {
                group.Setting("Enabled", true);
                group.Setting("Limit", 25);
            });
        }
    }

    [Fact]
    public async Task Definition_discovery_also_populates_the_options_list()
    {
        RamshaAssemblyHelpers.LoadSolutionDlls();
        var services = new ServiceCollection().AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSettingsServices();
        using var provider = services.BuildServiceProvider();
        Assert.Contains(typeof(Definitions), provider.GetRequiredService<IOptions<RamshaSettingsOptions>>().Value.DefinitionProviders);
        Assert.NotNull(await provider.GetRequiredService<ISettingDefinitionStore>().FindAsync("Root"));
    }

    [Fact]
    public void Group_provider_defaults_apply_to_empty_lists_but_preserve_explicit_restrictions()
    {
        var context = new SettingDefinitionContext();
        context.Group("General", group =>
        {
            group.Setting("One", true);
            group.Setting("Two", 1).Providers(["M"]);
        }).Providers(["G", "U"]);
        var definitions = context.Groups["General"].SettingDefinitions;
        Assert.Equal(new[] { "G", "U" }, definitions[0].Providers);
        Assert.Equal(new[] { "M" }, definitions[1].Providers);
    }

    [Fact]
    public async Task Runtime_uses_user_global_configuration_default_and_preserves_false_zero_empty()
    {
        using var database = new Database(new Dictionary<string, string?> { ["Number"] = "42" });
        var resolver = database.Services.GetRequiredService<ISettingResolver>();
        Assert.True(await resolver.ResolveAsync<bool>("Flag"));
        Assert.Equal(42, await resolver.ResolveAsync<int>("Number"));
        Assert.Equal("ar", await resolver.ResolveAsync<string>("Language"));
        await database.Manager.SetAsync("Flag", false, "G", null);
        Assert.False(await resolver.ResolveAsync<bool>("Flag"));
        await database.Manager.SetAsync("Number", 0, "G", null);
        Assert.Equal(0, await resolver.ResolveAsync<int>("Number"));
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        await database.Manager.SetAsync<string>("Language", "", "U", "alice");
        Assert.Equal("en", await resolver.ResolveAsync<string>("Language")); // Anonymous cannot use U.
        database.SignIn("alice");
        Assert.Equal("", await resolver.ResolveAsync<string>("Language"));
        await database.Manager.DeleteAsync("Language", "U", null);
        Assert.Equal("en", await resolver.ResolveAsync<string>("Language"));
        await database.Manager.DeleteAsync("Number", "G", null);
        Assert.Equal(42, await resolver.ResolveAsync<int>("Number"));
        Assert.Equal(10, await database.Manager.GetValueAsync<int>("Number", "U", null));
        Assert.True(await database.Manager.GetValueAsync<bool>("Flag", "U", null));
    }

    [Theory]
    [InlineData("Language", "\"en\"", "\"fr\"")]
    [InlineData("Flag", "true", "false")]
    [InlineData("Number", "1", "0")]
    [InlineData("Object", "{\"A\":1,\"B\":2}", "{\"A\":3}")]
    public async Task Json_updates_replace_not_merge_and_are_persisted_without_http(string name, string first, string second)
    {
        using var database = new Database();
        await database.Manager.SetAsync(name, first, "G", null);
        await database.Manager.SetAsync(name, second, "G", null);
        using var context = database.Open();
        var stored = await context.Settings.SingleAsync(x => x.Name == name);
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(second).RootElement, JsonDocument.Parse(stored.Value!).RootElement));
    }

    [Fact]
    public async Task Replace_false_type_validation_reset_and_provider_restrictions_are_enforced()
    {
        using var database = new Database();
        await database.Manager.SetAsync("Number", 5, "G", null);
        await database.Manager.SetAsync("Number", 9, "G", null, replaceExist: false);
        await database.Manager.SetAsync("Number", "12", "G", null, replaceExist: false);
        Assert.Equal(5, await database.Manager.GetValueAsync<int>("Number", "G", null));
        await Error(400, () => database.Manager.SetAsync("Number", "\"invalid\"", "G", null));
        await Error(400, () => database.Manager.SetAsync("Number", true, "G", null));
        await Error(400, () => database.Manager.SetAsync("Static", "\"no\"", "G", null));
        await Error(400, () => database.Manager.DeleteAsync("Static", "G", null));
        await Error(400, () => database.Manager.GetAllAsync("Missing", null));
        await Error(400, () => database.Manager.GetValueAsync("Language", "G", "unexpected"));
        await database.Manager.SetAsync("Number", (string?)null, "G", null);
        Assert.Equal(10, await database.Manager.GetValueAsync<int>("Number", "G", null));
        using var context = database.Open();
        Assert.False(await context.Settings.AnyAsync(x => x.Name == "Number"));
    }

    [Fact]
    public async Task A_failed_outer_unit_of_work_rolls_back_the_complete_mutation()
    {
        using var database = new Database();
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        var work = database.Services.GetRequiredService<IUnitOfWorkManager>();
        using (var outer = work.Begin(new UnitOfWorkOptions { IsTransactional = true }))
        {
            await database.Manager.SetAsync<string>("Language", "fr", "G", null);
            await outer.RollbackAsync();
        }
        Assert.Equal("en", await database.Manager.GetValueAsync<string>("Language", "G", null));
    }

    [Fact]
    public async Task Reserved_request_work_is_joined_and_not_committed_by_the_store()
    {
        using var database = new Database();
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        var work = database.Services.GetRequiredService<IUnitOfWorkManager>();
        using (var reserved = work.Reserve(RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName))
        {
            await database.Manager.SetAsync<string>("Language", "fr", "G", null);
            await database.Manager.SetAsync("Number", 99, "G", null);
            Assert.False(reserved.IsCompleted);
            Assert.False(reserved.IsReserved);
            await reserved.RollbackAsync();
        }
        Assert.Equal("en", await database.Manager.GetValueAsync<string>("Language", "G", null));
        Assert.Equal(10, await database.Manager.GetValueAsync<int>("Number", "G", null));
    }

    [Fact]
    public async Task Every_application_operation_enforces_authentication_scope_and_self_editability()
    {
        using var database = new Database();
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(401, () => app.GetAllAsync("G", null));
        await Error(401, () => app.GetValueAsync("Language", "U", "alice"));
        await Error(401, () => app.SetAsync("Language", Value("\"en\"", "U", "alice")));
        await Error(401, () => app.DeleteAsync("Language", "U", "alice"));
        database.SignIn("alice");
        await app.SetAsync("Language", Value("\"en\"", "U", null));
        Assert.Equal("en", await app.GetValueAsync("Language", "U", null));
        Assert.Single(await app.GetAllAsync("U", null));
        await Error(403, () => app.GetAllAsync("U", "bob"));
        await Error(403, () => app.GetValueAsync("Language", "U", "bob"));
        await Error(403, () => app.SetAsync("Language", Value("\"fr\"", "U", "bob")));
        await Error(403, () => app.DeleteAsync("Language", "U", "bob"));
        await Error(403, () => app.GetAllAsync("G", null));
        await Error(403, () => app.SetAsync("Flag", Value("true", "U", null)));
        await app.DeleteAsync("Language", "U", null);
        Assert.Equal("ar", await app.GetValueAsync("Language", "U", null));
        database.SignIn("admin", admin: true);
        await Error(400, () => app.GetAllAsync("Missing", null));
        await Error(400, () => app.GetValueAsync("Secret", "Missing", null));
        await Error(400, () => app.GetValueAsync("Secret", "G", "invalid"));
        await app.SetAsync("Language", Value("\"fr\"", "U", "bob"));
        Assert.Equal("fr", await app.GetValueAsync("Language", "U", "bob"));
        Assert.Equal("fr", (await app.GetAllAsync("U", "bob")).Single(s => s.Name == "Language").Value);
        await app.DeleteAsync("Language", "U", "bob");
        Assert.Equal("ar", await app.GetValueAsync("Language", "U", "bob"));
    }

    [Fact]
    public async Task Secrets_are_protected_at_rest_write_only_in_application_and_never_in_client_projection()
    {
        using var database = new Database();
        database.SignIn("admin", admin: true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        await app.SetAsync("Secret", Value("\"smtp-password\"", "G", null));
        using (var context = database.Open())
        {
            var raw = (await context.Settings.SingleAsync(x => x.Name == "Secret")).Value!;
            Assert.StartsWith("ramsha-protected:v1:", raw);
            Assert.DoesNotContain("smtp-password", raw);
        }
        Assert.Equal("smtp-password", await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<string>("Secret"));
        Assert.Null(await app.GetValueAsync("Secret", "G", null));
        var secret = (await app.GetAllAsync("G", null)).Single(s => s.Name == "Secret");
        Assert.True(secret.IsSecret);
        Assert.Null(secret.Value);
        var client = await database.Services.GetRequiredService<IClientSettingsReader>().GetAsync();
        Assert.Single(client);
        Assert.Equal("ar", client["Language"]);
        Assert.False(client.ContainsKey("Secret"));
        Assert.Equal("smtp-password", await new PersistSettingStore(database.Store).GetValueAsync(
            database.Definitions.Single(d => d.Name == "Secret"), "G", ""));
    }

    [Fact]
    public async Task Database_has_unique_scope_identity_and_detects_stale_updates()
    {
        using var database = new Database();
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        using (var context = database.Open())
        {
            context.Settings.Add(new Setting { Name = "Language", ProviderName = "G", ProviderKey = "", Value = "\"fr\"" });
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
        using var first = database.Open();
        using var second = database.Open();
        var one = await first.Settings.SingleAsync();
        var two = await second.Settings.SingleAsync();
        one.Value = "\"fr\""; one.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        await first.SaveChangesAsync();
        two.Value = "\"de\""; two.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Repository_maps_unique_and_concurrency_errors_to_conflicts()
    {
        using var database = new Database();
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        using var first = database.Open();
        using var second = database.Open();
        var one = await first.Settings.SingleAsync();
        var two = await second.Settings.SingleAsync();
        one.Value = "\"fr\""; one.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        await first.SaveChangesAsync();
        two.Value = "\"de\""; two.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        var provider = new Mock<IDbContextProvider<ISettingsManagementDbContext>>();
        provider.Setup(p => p.GetDbContextAsync()).ReturnsAsync(second);
        using var services = new ServiceCollection().AddSingleton(provider.Object).BuildServiceProvider();
        var repository = new EFSettingRepository { ServiceProvider = services };
        await Error(409, () => repository.FlushAsync());
        second.ChangeTracker.Clear();
        second.Settings.Add(new Setting { Name = "Language", ProviderName = "G", ProviderKey = "", Value = "\"de\"" });
        await Error(409, () => repository.FlushAsync());
    }

    [Fact]
    public async Task Public_bootstrap_exports_only_explicitly_client_safe_settings()
    {
        using var database = new Database();
        await database.Manager.SetAsync<string>("Secret", "private", "G", null);
        var service = new ApplicationConfigurationService(database.Services,
            database.Services.GetRequiredService<IPrincipalAccessor>(),
            Options.Create(new RamshaApplicationConfigurationOptions { Enabled = true }),
            Options.Create(new RamshaLocalizationEndpointOptions()));
        var result = await service.GetAsync();
        Assert.True(result.Succeeded);
        var json = JsonSerializer.Serialize(result.Value!.ExtraProperties);
        var values = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(result.Value.ExtraProperties["settings"]);
        Assert.Equal(new[] { "Language" }, values.Keys.ToArray());
        Assert.DoesNotContain("private", json);
        Assert.DoesNotContain("Secret", json);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task Unsafe_secret_definitions_fail_closed(bool publicValue, bool selfEditable, bool defaultValue)
    {
        var definitionProvider = new Mock<ISettingDefinitionProvider>();
        definitionProvider.Setup(p => p.Define(It.IsAny<ISettingDefinitionContext>())).Callback((ISettingDefinitionContext context) =>
        {
            context.Setting<string>("Unsafe", defaultValue ? "plaintext" : null)
                .Encrypt().ExposeToClient(publicValue).UserEditable(selfEditable);
        });
        using var services = new ServiceCollection().AddSingleton(definitionProvider.Object).BuildServiceProvider();
        var options = new RamshaSettingsOptions();
        options.DefinitionProviders.Add(typeof(ISettingDefinitionProvider));
        var definitions = new InMemorySettingDefinitionStore(services, Options.Create(options));
        await Assert.ThrowsAsync<InvalidOperationException>(() => definitions.GetAllAsync());
    }

    [Fact]
    public async Task Settings_http_api_enforces_authentication_and_scope_without_host_fallback_policy()
    {
        using var database = new Database();
        using var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(database.Services.GetRequiredService<IPrincipalAccessor>());
            services.AddSingleton(database.Services.GetRequiredService<ISettingsService>());
            services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, SettingsAuthentication>("test", _ => { });
            services.AddAuthorization();
            services.AddControllers().AddApplicationPart(typeof(SettingsController).Assembly);
        }).Configure(app =>
        {
            app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));
        using var client = server.CreateClient();
        foreach (var path in new[] { "/api/settings?providerName=G", "/api/settings/Language?providerName=U",
            "/api/settings/providers", "/api/settings/editor?providerName=G" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        database.SignIn("alice");
        using (var providers = await client.GetAsync("/api/settings/providers"))
        {
            Assert.Equal(HttpStatusCode.OK, providers.StatusCode);
            Assert.Equal("U", Assert.Single((await providers.Content.ReadFromJsonAsync<SettingManagementProviderDto[]>())!).Name);
            Assert.True(providers.Headers.CacheControl?.NoStore);
        }
        using (var editor = await client.GetAsync("/api/settings/editor?providerName=U"))
        {
            Assert.Equal(HttpStatusCode.OK, editor.StatusCode);
            Assert.Equal("alice", (await editor.Content.ReadFromJsonAsync<SettingEditorDto>())!.ProviderKey);
        }
        using (var denied = await client.GetAsync("/api/settings?providerName=G"))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using (var saved = await client.PostAsync("/api/settings/Language", new StringContent(
            "{\"providerName\":\"U\",\"settingValue\":\"en\"}", Encoding.UTF8, "application/json")))
            Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        using (var value = await client.GetAsync("/api/settings/Language?providerName=U"))
        {
            Assert.Equal(HttpStatusCode.OK, value.StatusCode);
            Assert.Contains("en", await value.Content.ReadAsStringAsync());
            Assert.True(value.Headers.CacheControl?.NoStore);
        }
        using (var denied = await client.DeleteAsync("/api/settings/Language?providerName=U&providerKey=bob"))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        database.SignIn("admin", admin: true);
        using var invalid = await client.PostAsync("/api/settings/Number", new StringContent(
            "{\"providerName\":\"G\",\"settingValue\":\"not-a-number\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Group_management_includes_unsaved_definitions_and_reports_exact_scope_presence()
    {
        using var database = new Database();
        foreach (var definition in database.Definitions.Where(d => d.Name != "Static")) definition.GroupName = "Module";
        database.Definitions.Single(d => d.Name == "Static").GroupName = "Other";
        database.SignIn("admin", admin: true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        var groups = await app.GetGroupsAsync("G", null);
        var group = Assert.Single(groups);
        Assert.Equal("Module", group.Name);
        Assert.Equal(5, group.SettingCount);
        Assert.Equal("Module settings", group.DisplayName);
        var definitions = await app.GetDefinitionsAsync("Module", "G", null);
        Assert.Equal(5, definitions.Count);
        var secret = Assert.Single(definitions, d => d.IsSecret);
        Assert.Null(secret.DefaultValue);
        Assert.Equal("System.Int32", definitions.Single(d => d.Name == "Number").ValueType);
        var unsaved = await app.GetAllAsync("G", null, "Module");
        Assert.Equal(5, unsaved.Count);
        Assert.All(unsaved, d => { Assert.Equal("Module", d.GroupName); Assert.False(d.HasOverride); });
        Assert.Equal(10, unsaved.Single(d => d.Name == "Number").Value);
        await app.SetAsync("Number", Value("0", "G", null));
        await app.SetAsync("Flag", Value("false", "G", null));
        await app.SetAsync("Language", Value("\"\"", "G", null));
        var saved = await app.GetAllAsync("G", null, "Module");
        Assert.Equal(0, saved.Single(d => d.Name == "Number").Value);
        Assert.Equal(false, saved.Single(d => d.Name == "Flag").Value);
        Assert.Equal("", saved.Single(d => d.Name == "Language").Value);
        Assert.All(saved.Where(d => d.Name is "Number" or "Flag" or "Language"), d => Assert.True(d.HasOverride));
        await app.DeleteAsync("Number", "G", null);
        Assert.False((await app.GetAllAsync("G", null, "Module")).Single(d => d.Name == "Number").HasOverride);
        // Unfiltered calls keep root settings and their existing definition-default semantics.
        database.Definitions.Single(d => d.Name == "Object").GroupName = null;
        Assert.Contains(await app.GetAllAsync("G", null), d => d.Name == "Object" && d.GroupName is null);
        Assert.DoesNotContain(await app.GetAllAsync("G", null, "Module"), d => d.Name == "Object");
        await Error(404, () => app.GetAllAsync("G", null, "Missing"));
        await Error(400, () => app.GetAllAsync("G", null, " "));
    }

    [Fact]
    public async Task Groups_do_not_bypass_authorization_or_decrypt_management_secrets()
    {
        using var database = new Database();
        foreach (var definition in database.Definitions) definition.GroupName = definition.Name == "Secret" ? "Private" : "Module";
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(401, () => app.GetGroupsAsync("U", null));
        await Error(401, () => app.GetDefinitionsAsync("Module", "U", null));
        database.SignIn("alice");
        Assert.Equal("Module", Assert.Single(await app.GetGroupsAsync("U", null)).Name);
        Assert.Equal("Language", Assert.Single(await app.GetDefinitionsAsync("Module", "U", null)).Name);
        Assert.Empty(await app.GetDefinitionsAsync("Private", "U", null));
        Assert.Empty(await app.GetAllAsync("U", null, "Private"));
        await Error(403, () => app.GetGroupsAsync("G", null));
        await Error(403, () => app.GetDefinitionsAsync("Module", "U", "bob"));
        database.SignIn("admin", admin: true);
        await app.SetAsync("Secret", Value("\"fake-secret\"", "G", null));
        // Deliberately unreadable ciphertext: management presence/metadata must still work without decrypting it.
        using (var context = database.Open())
        {
            var row = await context.Settings.SingleAsync(s => s.Name == "Secret");
            row.Value = "not-readable-ciphertext";
            await context.SaveChangesAsync();
        }
        var secret = Assert.Single(await app.GetAllAsync("G", null, "Private"));
        Assert.True(secret.IsSecret); Assert.True(secret.HasOverride); Assert.Null(secret.Value);
        Assert.Null(Assert.Single(await app.GetDefinitionsAsync("Private", "G", null)).DefaultValue);
    }

    [Fact]
    public async Task Trusted_group_reader_uses_user_global_configuration_default_chain_and_can_read_secrets()
    {
        using var database = new Database(new() { ["Module:Number"] = "4" });
        foreach (var definition in database.Definitions.Where(d => d.Name != "Static")) definition.GroupName = "Module";
        database.SignIn("alice");
        var reader = database.Services.GetRequiredService<ISettingGroupReader>();
        Assert.Equal(4, (await reader.GetAsync("Module"))["Number"]);
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        await database.Manager.SetAsync<string>("Language", "fr", "U", "alice");
        await database.Manager.SetAsync<string>("Secret", "fake-secret", "G", null);
        await database.Manager.SetAsync("Flag", false, "G", null);
        var values = await reader.GetAsync("Module");
        Assert.Equal("fr", values["Language"]);
        Assert.Equal(false, values["Flag"]);
        Assert.Equal("fake-secret", values["Secret"]);
        Assert.DoesNotContain("Static", values.Keys);
        database.SignIn("bob");
        Assert.Equal("en", (await reader.GetAsync("Module"))["Language"]);
        await database.Manager.DeleteAsync("Language", "G", null);
        Assert.Equal("ar", (await reader.GetAsync("Module"))["Language"]);
    }

    [Fact]
    public async Task Group_http_routes_filter_values_and_metadata_and_enforce_scope()
    {
        using var database = new Database();
        database.Definitions[0].GroupName = "Module";
        database.Groups.Add(new("ModuleRoot"));
        database.Groups.Add(new("Module") { ParentName = "ModuleRoot" });
        using var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(database.Services.GetRequiredService<IPrincipalAccessor>());
            services.AddSingleton(database.Services.GetRequiredService<ISettingsService>());
            services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, SettingsAuthentication>("test", _ => { });
            services.AddAuthorization();
            services.AddControllers().AddApplicationPart(typeof(SettingsController).Assembly);
        }).Configure(app =>
        {
            app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));
        using var client = server.CreateClient();
        foreach (var path in new[] { "/api/settings/groups?providerName=G", "/api/settings/groups/Module/definitions?providerName=G" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        database.SignIn("admin", admin: true);
        foreach (var path in new[] { "/api/settings/groups?providerName=G", "/api/settings/groups/Module/definitions?providerName=G",
            "/api/settings?groupName=Module&providerName=G" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Contains("Module", await response.Content.ReadAsStringAsync());
        }
        using (var response = await client.GetAsync("/api/settings?groupName=Module&providerName=G"))
        {
            var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(1, json.RootElement.GetArrayLength());
            Assert.False(json.RootElement[0].GetProperty("hasOverride").GetBoolean());
        }
        using (var response = await client.GetAsync("/api/settings?groupName=ModuleRoot&providerName=G&includeChildren=true"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Language", await response.Content.ReadAsStringAsync());
        }
        using (var response = await client.GetAsync("/api/settings/groups/ModuleRoot/definitions?providerName=G&includeChildren=true"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Language", await response.Content.ReadAsStringAsync());
        }
        using (var response = await client.GetAsync("/api/settings?providerName=G&includeChildren=true"))
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using (var response = await client.GetAsync("/api/settings/groups/Missing/definitions?providerName=G"))
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        database.SignIn("alice");
        using (var response = await client.GetAsync("/api/settings/groups?providerName=G"))
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using (var response = await client.GetAsync("/api/settings/groups/Module/definitions?providerName=U&providerKey=bob"))
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Nested_group_catalog_keeps_visible_ancestors_and_filters_every_descendant_by_scope()
    {
        using var database = new Database();
        database.Groups.Add(new("Tree"));
        database.Groups.Add(new("Tree.Visible") { ParentName = "Tree" });
        database.Groups.Add(new("Tree.Secret") { ParentName = "Tree" });
        database.Definitions[0].GroupName = "Tree.Visible";
        database.Definitions.Single(d => d.Name == "Secret").GroupName = "Tree.Secret";
        database.SignIn("alice");
        var app = database.Services.GetRequiredService<ISettingsService>();
        var groups = await app.GetGroupsAsync("U", null);
        Assert.Equal(2, groups.Count);
        var parent = groups.Single(g => g.Name == "Tree");
        Assert.Equal(0, parent.SettingCount); Assert.Equal(1, parent.TotalSettingCount);
        Assert.Equal("Tree", groups.Single(g => g.Name == "Tree.Visible").ParentName);
        Assert.DoesNotContain(groups, g => g.Name == "Tree.Secret");
        Assert.Empty(await app.GetAllAsync("U", null, "Tree"));
        Assert.Equal("Language", Assert.Single(await app.GetAllAsync("U", null, "Tree", true)).Name);
        Assert.Equal("Language", Assert.Single(await app.GetDefinitionsAsync("Tree", "U", null, true)).Name);
        await Error(400, () => app.GetAllAsync("U", null, null, true));
        await Error(403, () => app.GetAllAsync("G", null, "Tree", true));
        database.SignIn("admin", admin: true);
        Assert.Equal(2, (await app.GetDefinitionsAsync("Tree", "G", null, true)).Count);
    }

    [Fact]
    public async Task Runtime_and_management_group_reads_batch_by_scope_without_cross_scope_values_or_secret_decryption()
    {
        var counter = new SettingsReadCounter();
        using var database = new Database(interceptor: counter);
        foreach (var definition in database.Definitions.Where(d => d.Name != "Static")) definition.GroupName = "Batch";
        database.SignIn("alice", admin: true);
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        await database.Manager.SetAsync<string>("Language", "fr", "U", "alice");
        await database.Manager.SetAsync<string>("Language", "de", "U", "bob");
        await database.Manager.SetAsync("Number", 0, "G", null);
        await database.Manager.SetAsync("Flag", false, "G", null);
        await database.Manager.SetAsync<string>("Secret", "fake-secret", "G", null);
        var reader = database.Services.GetRequiredService<ISettingGroupReader>();
        counter.Reads = 0;
        var values = await reader.GetAsync("Batch");
        Assert.Equal(2, counter.Reads); // One U query, one G query, not one query per setting.
        Assert.Equal("fr", values["Language"]); Assert.Equal(0, values["Number"]);
        Assert.Equal(false, values["Flag"]); Assert.Equal("fake-secret", values["Secret"]);
        using (var context = database.Open())
        {
            var row = await context.Settings.SingleAsync(x => x.Name == "Secret");
            row.Value = "unreadable-ciphertext";
            await context.SaveChangesAsync();
        }
        counter.Reads = 0;
        var managed = await database.Services.GetRequiredService<ISettingsService>().GetAllAsync("G", null, "Batch");
        Assert.Equal(1, counter.Reads);
        var secret = managed.Single(x => x.Name == "Secret");
        Assert.True(secret.HasOverride); Assert.True(secret.IsSecret); Assert.Null(secret.Value);
        // No value cache survives a provider key change.
        await database.Manager.DeleteAsync("Secret", "G", null);
        database.SignIn("bob");
        Assert.Equal("de", (await reader.GetAsync("Batch"))["Language"]);
    }

    [Fact]
    public async Task Large_batch_reads_are_chunked_and_do_not_query_inaccessible_settings()
    {
        var counter = new SettingsReadCounter();
        using var database = new Database(interceptor: counter);
        for (var i = 0; i < 260; i++)
        {
            var definition = SettingDefinition.Create("Bulk." + i, i);
            definition.GroupName = "Bulk";
            definition.Providers = ["G", "M"];
            database.Definitions.Add(definition);
        }
        database.SignIn("alice");
        counter.Reads = 0;
        var values = await database.Services.GetRequiredService<ISettingGroupReader>().GetAsync("Bulk");
        Assert.Equal(260, values.Count);
        Assert.Equal(259, values["Bulk.259"]);
        Assert.Equal(2, counter.Reads); // G chunks of 256 and 4; U is not permitted for these definitions.
    }

    private sealed class SettingsReadCounter : DbCommandInterceptor
    {
        public int Reads { get; set; }
        private void Count(DbCommand command)
        {
            if (command.CommandText.Contains("SELECT", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("\"Settings\"", StringComparison.Ordinal)) Reads++;
        }
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        { Count(command); return result; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Count(command); return ValueTask.FromResult(result); }
    }

    public sealed class SettingsAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder, IPrincipalAccessor principal)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            => Task.FromResult(principal.Principal?.Identity?.IsAuthenticated == true
                ? AuthenticateResult.Success(new AuthenticationTicket(principal.Principal, Scheme.Name)) : AuthenticateResult.NoResult());
    }

    [Fact]
    public async Task Consumer_settings_module_supplies_resolvers_api_and_replaceable_context()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddModule<ConsumerModule>());
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.NotNull(services.GetRequiredService<ISettingsService>());
        Assert.IsType<PersistSettingStore>(services.GetRequiredService<ISettingStore>());
        Assert.IsType<SettingValueProtector>(services.GetRequiredService<ISettingValueProtector>());
        Assert.NotNull(services.GetRequiredService<ISettingRepository>());
        Assert.Equal(typeof(ConsumerContext), services.GetRequiredService<IEfDbContextTypeProvider>().GetDbContextType(typeof(ISettingsManagementDbContext)));
        var resolvers = services.GetRequiredService<ISettingValueResolverManager>().Resolvers;
        Assert.Equal(new[] { "U", "G", "C", "M" }, resolvers.Select(r => r.GetProviderName()).ToArray());
        Assert.NotNull(await services.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(Ramsha.SettingsManagement.Shared.SettingsManagementPermissions.Default));
        Assert.Contains(services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>(),
            action => action.ControllerTypeInfo.AsType() == typeof(SettingsController));
    }

    public class ConsumerModule : RamshaModule
    {
        public override void Register(RegisterContext context) => context.DependsOn<SettingsManagementModule>();
        public override void BuildServices(BuildServicesContext context)
            => context.Services.AddRamshaDbContext<ConsumerContext>(o => o.ReplaceDbContext<ISettingsManagementDbContext>());
    }

    public class ConsumerContext(DbContextOptions<ConsumerContext> options)
        : RamshaEFDbContext<ConsumerContext>(options), ISettingsManagementDbContext
    {
        public DbSet<Setting> Settings => Set<Setting>();
        protected override void OnModelCreating(ModelBuilder builder) { base.OnModelCreating(builder); builder.ConfigureSettingsManagement(); }
    }

    [Fact]
    public async Task Editor_and_provider_discovery_keep_self_service_and_exact_target_values_without_secret_decryption()
    {
        using var database = new Database();
        foreach (var d in database.Definitions) d.GroupName = "Module";
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(401, () => app.GetProvidersAsync());
        await Error(401, () => app.GetEditorAsync("G", null));
        database.SignIn("admin", admin: true);
        Assert.Equal(new[] { "U", "G" }, (await app.GetProvidersAsync()).Select(p => p.Name));
        var unsaved = await app.GetEditorAsync("G", null, "Module");
        Assert.Equal("", unsaved.ProviderKey);
        var number = unsaved.Settings.Single(s => s.Definition.Name == "Number");
        Assert.Null(number.OverrideValue); Assert.False(number.HasOverride);
        Assert.Equal(10, number.Definition.DefaultValue); Assert.True(number.CanEdit); Assert.False(number.CanReset);
        await app.SetAsync("Number", Value("0", "G", null));
        await app.SetAsync("Flag", Value("false", "G", null));
        await app.SetAsync("Language", Value("\"\"", "U", "alice"));
        using (var db = database.Open())
        {
            db.Settings.Add(new Setting { Id = Guid.NewGuid(), Name = "Secret", ProviderName = "G", ProviderKey = "", Value = "corrupt-ciphertext" });
            await db.SaveChangesAsync();
        }
        var saved = await app.GetEditorAsync("G", null);
        Assert.Equal(0, saved.Settings.Single(s => s.Definition.Name == "Number").OverrideValue);
        Assert.Equal(false, saved.Settings.Single(s => s.Definition.Name == "Flag").OverrideValue);
        var secret = saved.Settings.Single(s => s.Definition.Name == "Secret");
        Assert.True(secret.HasOverride); Assert.Null(secret.OverrideValue); Assert.Null(secret.Definition.DefaultValue);
        Assert.True(secret.CanEdit); Assert.True(secret.CanReset);
        Assert.DoesNotContain(saved.Settings, s => s.Definition.Name == "Static");
        database.SignIn("alice");
        Assert.Equal("U", Assert.Single(await app.GetProvidersAsync()).Name);
        var own = Assert.Single((await app.GetEditorAsync("U", null)).Settings);
        Assert.Equal("Language", own.Definition.Name); Assert.Equal("", own.OverrideValue); Assert.True(own.HasOverride);
        await Error(403, () => app.GetEditorAsync("U", "bob"));
        await Error(403, () => app.GetEditorAsync("G", null));
        await Error(400, () => app.GetEditorAsync("U", null, includeChildren: true));
    }

    [Fact]
    public async Task Host_authorizer_filters_before_reads_and_enforces_write_reset_on_existing_and_new_endpoints()
    {
        var authorizer = new Mock<ISettingManagementAuthorizer>();
        authorizer.Setup(a => a.AuthorizeAsync(It.IsAny<SettingManagementResource>()))
            .Returns((SettingManagementResource resource) =>
            {
                if (resource.SettingName == "Secret" || resource.SettingName == "Number" && resource.Operation != SettingManagementOperation.Read)
                    throw new RamshaErrorException((RamshaResultStatus)403, "Denied item");
                return Task.FromResult(new SettingManagementAccess(true));
            });
        using var database = new Database(authorizer: authorizer.Object);
        foreach (var d in database.Definitions) d.GroupName = "Module";
        database.SignIn("delegated-admin"); // Host may grant scoped management without the global admin claim.
        var app = database.Services.GetRequiredService<ISettingsService>();
        var editor = await app.GetEditorAsync("G", null, "Module");
        Assert.DoesNotContain(editor.Settings, s => s.Definition.Name == "Secret");
        Assert.False(editor.Settings.Single(s => s.Definition.Name == "Number").CanEdit);
        Assert.DoesNotContain(await app.GetAllAsync("G", null), s => s.Name == "Secret");
        Assert.DoesNotContain(await app.GetDefinitionsAsync("Module", "G", null), s => s.Name == "Secret");
        Assert.Equal(4, Assert.Single(await app.GetGroupsAsync("G", null)).SettingCount);
        await Error(403, () => app.GetValueAsync("Secret", "G", null));
        await Error(403, () => app.SetAsync("Number", Value("12", "G", null)));
        await Error(403, () => app.DeleteAsync("Number", "G", null));
        await Error(403, () => app.SetAsync("Number", Value("null", "G", null)));
        authorizer.Verify(a => a.AuthorizeAsync(It.Is<SettingManagementResource>(r =>
            r.Operation == SettingManagementOperation.Reset && r.SettingName == "Number" && r.ProviderKey == "")), Times.Exactly(2));
        using var context = database.Open(); Assert.Empty(context.Settings);
    }

    [Fact]
    public async Task Custom_management_target_is_normalized_authorized_and_isolated_from_current_runtime_scope()
    {
        var authorizer = new Mock<ISettingManagementAuthorizer>();
        authorizer.Setup(a => a.AuthorizeAsync(It.IsAny<SettingManagementResource>()))
            .Returns((SettingManagementResource r) =>
            {
                if (r.ProviderName != "Company" || r.Operation != SettingManagementOperation.DiscoverProvider && r.ProviderKey != "a")
                    throw new RamshaErrorException((RamshaResultStatus)403, "Foreign target");
                return Task.FromResult(new SettingManagementAccess(true));
            });
        using var database = new Database(authorizer: authorizer.Object);
        database.SignIn("delegated");
        database.Services.GetRequiredService<IOptions<SettingsManagementOptions>>().Value.ManagerResolvers.Add<ExampleCompanyManagerResolver>();
        var app = database.Services.GetRequiredService<ISettingsService>();
        Assert.Equal("Company", Assert.Single(await app.GetProvidersAsync()).Name);
        await app.SetAsync("Number", Value("7", "Company", " A "));
        var editor = await app.GetEditorAsync("Company", " A ");
        Assert.Equal("a", editor.ProviderKey);
        Assert.Equal(7, editor.Settings.Single(s => s.Definition.Name == "Number").OverrideValue);
        await Error(403, () => app.GetEditorAsync("Company", "b"));
        await Error(403, () => app.GetValueAsync("Number", "Company", "b"));
        await Error(403, () => app.SetAsync("Number", Value("99", "Company", "b")));
        await Error(403, () => app.DeleteAsync("Number", "Company", "b"));
        authorizer.Verify(a => a.AuthorizeAsync(It.Is<SettingManagementResource>(r =>
            r.Operation == SettingManagementOperation.Write && r.SettingName == "Number" && r.ProviderKey == "a")), Times.Exactly(2)); // Write plus editor capability check.
    }

    public sealed class ExampleCompanyManagerResolver(ISettingManagerStore store) : SettingManagerResolver("Company", store)
    {
        protected override string GetNormalizedProviderKey(string key) => key.Trim().ToLowerInvariant();
        public override Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(IReadOnlyList<SettingDefinition> definitions, string key)
            => ((IBatchSettingManagerStore)store).GetValuesAsync(definitions, "Company", NormalizeProviderKey(key), includeSecretValues: false);
    }

    private static SetSettingInfo Value(string json, string provider, string? key)
        => new() { SettingValue = JsonDocument.Parse(json).RootElement.Clone(), ProviderName = provider, ProviderKey = key };
    private static async Task Error(int status, Func<Task> action)
        => Assert.Equal(status, (int)(await Assert.ThrowsAsync<RamshaErrorException>(action)).Status);

    private sealed class Database : IDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private ClaimsPrincipal principal = new();
        public ServiceProvider Services { get; }
        public List<SettingGroupDefinition> Groups { get; } = [];
        private readonly DbCommandInterceptor? interceptor;
        public List<SettingDefinition> Definitions { get; } = [
            SettingDefinition.Create("Language", "ar"), SettingDefinition.Create("Flag", true),
            SettingDefinition.Create("Number", 10), SettingDefinition.Create<Dictionary<string, int>>("Object"),
            SettingDefinition.Create<string>("Secret"), SettingDefinition.Create("Static", "static")];
        public ISettingManager Manager => Services.GetRequiredService<ISettingManager>();
        public ISettingManagerStore Store => Services.GetRequiredService<ISettingManagerStore>();
        public Database(Dictionary<string, string?>? configuration = null, DbCommandInterceptor? interceptor = null, ISettingManagementAuthorizer? authorizer = null, Action<IServiceCollection>? configure = null)
        {
            this.interceptor = interceptor;
            connection.Open();
            Definitions[0].IsUserEditable = true;
            Definitions[0].IsVisibleToClients = true;
            Definitions.Single(d => d.Name == "Secret").IsEncrypted = true;
            Definitions.Single(d => d.Name == "Static").Providers = ["M"];
            var definitions = new Mock<ISettingDefinitionStore>();
            definitions.Setup(d => d.FindAsync(It.IsAny<string>())).Returns((string name) => Task.FromResult(Definitions.SingleOrDefault(d => d.Name == name)));
            definitions.Setup(d => d.GetAllAsync()).ReturnsAsync(Definitions);
            IReadOnlyList<SettingGroupDefinition> Catalog() => Groups.Concat(Definitions.Where(d => d.GroupName is not null)
                .GroupBy(d => d.GroupName!).Select(g => new SettingGroupDefinition(g.Key)
                { DisplayName = g.Key + " settings", SettingDefinitions = g.ToList() })).DistinctBy(g => g.Name).ToArray();
            definitions.Setup(d => d.GetGroupsAsync()).ReturnsAsync(() => Catalog());
            definitions.Setup(d => d.FindGroupAsync(It.IsAny<string>())).ReturnsAsync((string name) => Catalog().SingleOrDefault(g => g.Name == name));
            definitions.Setup(d => d.GetByGroupAsync(It.IsAny<string>())).ReturnsAsync((string name) =>
                Definitions.Where(d => d.GroupName == name).ToArray());
            definitions.Setup(d => d.GetByGroupAsync(It.IsAny<string>(), It.IsAny<bool>())).ReturnsAsync((string name, bool includeChildren) =>
            {
                var groups = SettingGroupHierarchy.SelectNames(Catalog(), name, includeChildren);
                return Definitions.Where(d => d.GroupName is not null && groups.Contains(d.GroupName)).ToArray();
            });
            var user = new Mock<ICurrentUser>();
            user.SetupGet(u => u.Id).Returns(() => principal.FindFirstValue(ClaimTypes.NameIdentifier));
            user.Setup(u => u.IsAuthenticated()).Returns(() => principal.Identity?.IsAuthenticated == true);
            var accessor = new Mock<IPrincipalAccessor>();
            accessor.SetupGet(p => p.Principal).Returns(() => principal);
            var services = new ServiceCollection().AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(configuration ?? []).Build());
            services.AddSettingsServices();
            services.AddSettingsManagementDomainServices();
            services.AddAuthorization(ModulePermissionTestPolicies.Settings);
            services.AddSingleton(definitions.Object).AddSingleton(user.Object).AddSingleton(accessor.Object);
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.AddSingleton<ISettingValueProtector, SettingValueProtector>();
            services.AddTransient<UserSettingManagerResolver>().AddTransient<GlobalSettingManagerResolver>();
            services.AddTransient<ExampleCompanyManagerResolver>();
            services.AddTransient<ISettingsService, SettingsService>();
            if (authorizer is not null) services.AddSingleton(authorizer);
            services.AddSingleton<ICurrentUnitOfWork, CurrentUnitOfWork>();
            services.AddScoped<Ramsha.UnitOfWork.UnitOfWork>();
            services.AddScoped<IUnitOfWorkManager, UnitOfWorkManager>();
            services.AddDbContext<Context>(o =>
            {
                o.UseSqlite(connection);
                if (interceptor is not null) o.AddInterceptors(interceptor);
            });
            services.AddTransient<IDbContextProvider<ISettingsManagementDbContext>, ContextProvider>();
            services.AddTransient<ISettingRepository>(sp => new EFSettingRepository { ServiceProvider = sp });
            configure?.Invoke(services);
            Services = services.BuildServiceProvider();
            using var context = Open(); context.Database.EnsureCreated();
        }
        public void SignIn(string id, bool admin = false)
        {
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, id) };
            if (admin) claims.Add(new("settings-admin", "true"));
            principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }
        public Context Open()
        {
            var options = new DbContextOptionsBuilder<Context>().UseSqlite(connection);
            if (interceptor is not null) options.AddInterceptors(interceptor);
            return new(options.Options);
        }
        public void Dispose() { Services.Dispose(); connection.Dispose(); }
    }

    private sealed class ContextProvider(IUnitOfWorkManager work) : IDbContextProvider<ISettingsManagementDbContext>
    {
        public Task<ISettingsManagementDbContext> GetDbContextAsync()
        {
            var unit = work.Current ?? throw new InvalidOperationException("Missing unit of work.");
            if (unit.FindDatabaseApi("settings") is EfCoreDatabaseApi existing)
                return Task.FromResult((ISettingsManagementDbContext)existing.DbContext);
            var context = unit.ServiceProvider.GetRequiredService<Context>();
            unit.AddDatabaseApi("settings", new EfCoreDatabaseApi(context));
            if (unit.Options.IsTransactional)
                unit.AddTransactionApi("settings", new EfCoreTransactionApi(context.Database.BeginTransaction()));
            return Task.FromResult<ISettingsManagementDbContext>(context);
        }
    }

    private sealed class Context(DbContextOptions<Context> options) : DbContext(options), ISettingsManagementDbContext
    {
        public IServiceProvider ServiceProvider { get; set; } = null!;
        public void Init(EfDbContextInitContext context) { }
        public DbSet<Setting> Settings => Set<Setting>();
        protected override void OnModelCreating(ModelBuilder builder) { base.OnModelCreating(builder); builder.ConfigureSettingsManagement(); }
    }
}
