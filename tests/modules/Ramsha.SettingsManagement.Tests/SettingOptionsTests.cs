using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Localization.Abstractions;
using Ramsha.Security.Claims;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Api;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    public enum Valuation { Fifo = 1, Lifo = 2, Average = 3 }

    private static SettingDefinition Choice<T>(string name, T defaultValue,
        Action<SettingOptionsBuilder> configure, bool multi = false)
    {
        var definition = SettingDefinition.Create(name, defaultValue);
        definition.GroupName = "Choices";
        var builder = new SettingDefinitionBuilder(definition);
        if (multi) builder.MultiOption(configure); else builder.SingleOption(configure);
        return definition;
    }

    [Fact]
    public async Task Enum_single_roundtrips_typed_canonical_names_and_rejects_unknown_values()
    {
        using var database = new Database();
        var definition = Choice("Inventory:Valuation", Valuation.Fifo, o => o.FromEnum<Valuation>());
        database.Definitions.Add(definition);
        database.SignIn("admin", true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        await app.SetAsync(definition.Name, Value("\"Lifo\"", "G", null));
        Assert.Equal(Valuation.Lifo, await database.Manager.GetValueAsync<Valuation>(definition.Name, "G", null));
        Assert.Equal(Valuation.Lifo, await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<Valuation>(definition.Name));
        using (var db = database.Open())
            Assert.Equal("\"Lifo\"", (await db.Settings.SingleAsync(x => x.Name == definition.Name)).Value);
        var error = await Assert.ThrowsAsync<RamshaErrorException>(() => app.SetAsync(definition.Name, Value("\"Unknown\"", "G", null)));
        Assert.Contains(definition.Name, error.LocalizationArguments!);
        Assert.Equal("Settings:InvalidValue", error.LocalizationKey);
        Assert.DoesNotContain("Unknown", string.Join(" ", error.LocalizationArguments!));
        await Error(400, () => database.Manager.SetAsync(definition.Name, "99", "G", null));
        await database.Manager.SetAsync(definition.Name, Valuation.Average, "G", null);
        Assert.Equal(Valuation.Average, await database.Manager.GetValueAsync<Valuation>(definition.Name, "G", null));
        // Existing numeric enum rows can still be read; new writes canonicalize names.
        using (var db = database.Open())
        {
            (await db.Settings.SingleAsync(x => x.Name == definition.Name)).Value = "2";
            await db.SaveChangesAsync();
        }
        Assert.Equal(Valuation.Lifo, await database.Manager.GetValueAsync<Valuation>(definition.Name, "G", null));
        await database.Manager.SetAsync(definition.Name, "null", "G", null);
        Assert.Equal(Valuation.Fifo, await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<Valuation>(definition.Name));
    }

    [Fact]
    public async Task Multi_enum_lists_and_string_arrays_validate_and_keep_empty_override()
    {
        using var database = new Database();
        var enums = Choice("Pos:Modes", new List<Valuation>(), o => o.FromEnum<Valuation>(), multi: true);
        var strings = Choice("Pos:Features", Array.Empty<string>(), o => o.Add("cash").Add("card"), multi: true);
        database.Definitions.AddRange([enums, strings]);
        await database.Manager.SetAsync(enums.Name, new List<Valuation> { Valuation.Fifo, Valuation.Lifo }, "G", null);
        Assert.Equal(new[] { Valuation.Fifo, Valuation.Lifo },
            await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<List<Valuation>>(enums.Name));
        await database.Manager.SetAsync(strings.Name, new[] { "card", "cash" }, "G", null);
        Assert.Equal(new[] { "card", "cash" }, await database.Manager.GetValueAsync<string[]>(strings.Name, "G", null));
        await Error(400, () => database.Manager.SetAsync(strings.Name, "[\"cash\",\"cash\"]", "G", null));
        await Error(400, () => database.Manager.SetAsync(strings.Name, "[\"cash\",\"missing\"]", "G", null));
        await Error(400, () => database.Manager.SetAsync(strings.Name, "[null]", "G", null));
        await Error(400, () => database.Manager.SetAsync(strings.Name, "\"cash\"", "G", null));
        await Error(400, () => database.Manager.SetAsync(enums.Name, "[99]", "G", null));
        await database.Manager.SetAsync(strings.Name, Array.Empty<string>(), "G", null);
        Assert.Empty((await database.Manager.GetValueAsync<string[]>(strings.Name, "G", null))!);
        Assert.True(await database.Store.HasValueAsync(strings, "G", null));
        using (var db = database.Open())
            Assert.Equal("[]", (await db.Settings.SingleAsync(x => x.Name == strings.Name)).Value);
        await database.Manager.SetAsync<string[]>(strings.Name, null, "G", null);
        Assert.False(await database.Store.HasValueAsync(strings, "G", null));
    }

    [Fact]
    public async Task Nullable_enum_empty_string_and_integer_choices_keep_existing_reset_semantics()
    {
        using var database = new Database();
        var nullable = Choice<Valuation?>("Payment:Default", null, o => o.FromEnum<Valuation>());
        var empty = Choice("Payment:OptionalCode", "", o => o.Add("cash").AllowEmpty());
        var number = Choice("Payroll:Days", 5, o => o.Add(5).Add(6));
        database.Definitions.AddRange([nullable, empty, number]);
        Assert.Null(await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<Valuation?>(nullable.Name));
        await database.Manager.SetAsync<Valuation?>(nullable.Name, Valuation.Lifo, "G", null);
        Assert.Equal(Valuation.Lifo, await database.Manager.GetValueAsync<Valuation?>(nullable.Name, "G", null));
        await database.Manager.SetAsync<Valuation?>(nullable.Name, null, "G", null);
        Assert.Null(await database.Manager.GetValueAsync<Valuation?>(nullable.Name, "G", null));
        await database.Manager.SetAsync<string>(empty.Name, "", "G", null);
        Assert.True(await database.Store.HasValueAsync(empty, "G", null));
        await database.Manager.SetAsync(number.Name, 6, "G", null);
        await Error(400, () => database.Manager.SetAsync(number.Name, 7, "G", null));
        var required = Choice("Payment:Required", "cash", o => o.Add("cash"));
        database.Definitions.Add(required);
        await Error(400, () => database.Manager.SetAsync(required.Name, "\"\"", "G", null));
    }

    [Fact]
    public async Task Dynamic_GUID_choices_lookup_all_selected_values_and_reject_disabled_missing_and_duplicates()
    {
        var source = new WarehouseOptions();
        var first = Guid.NewGuid(); var last = Guid.NewGuid(); var disabled = Guid.NewGuid();
        source.Items = [new(first, "First"), new(last, "Last"), new(disabled, "Disabled", IsEnabled: false)];
        using var database = new Database(configure: services => services.AddSingleton(source));
        var single = Choice<Guid?>("Inventory:Warehouse", null, o => o.UseProvider<WarehouseOptions>("warehouses"));
        var multi = Choice("Pos:Warehouses", new List<Guid>(), o => o.UseProvider<WarehouseOptions>(), multi: true);
        database.Definitions.AddRange([single, multi]);
        await database.Manager.SetAsync<Guid?>(single.Name, last, "G", null);
        Assert.Equal(last, await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<Guid?>(single.Name));
        await database.Manager.SetAsync(multi.Name, new List<Guid> { first, last }, "G", null);
        Assert.Equal(new[] { first, last }, await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<List<Guid>>(multi.Name));
        Assert.Equal(0, source.SearchCalls); // Membership never depends on a search page.
        Assert.True(source.LookupCalls > 0);
        await Error(400, () => database.Manager.SetAsync<Guid?>(single.Name, disabled, "G", null));
        await Error(400, () => database.Manager.SetAsync<Guid?>(single.Name, Guid.NewGuid(), "G", null));
        await Error(400, () => database.Manager.SetAsync(multi.Name, new List<Guid> { first, disabled }, "G", null));
        var duplicateJson = $"[\"{first.ToString().ToUpperInvariant()}\",\"{first}\"]";
        await Error(400, () => database.Manager.SetAsync(multi.Name, duplicateJson, "G", null));
        // Direct low-level store writes cannot bypass validation either.
        await Error(400, () => database.Store.SetAsync<Guid?>(single, disabled, "G", null));
        source.Items = [new(first, "First")];
        Assert.Equal(last, await database.Manager.GetValueAsync<Guid?>(single.Name, "G", null)); // No implicit data loss on read.
        database.SignIn("admin", true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        var stale = Assert.Single(await app.LookupOptionsAsync(single.Name, "G", null, [JsonSerializer.SerializeToElement(last)]));
        Assert.True(stale.IsStale); Assert.False(stale.IsEnabled);
        await Error(400, () => database.Manager.SetAsync<Guid?>(single.Name, last, "G", null));
        await database.Manager.DeleteAsync(single.Name, "G", null); // Reset doesn't require the old option to exist.
    }

    [Fact]
    public async Task Metadata_exposes_static_choices_and_loads_dynamic_choices_lazily_or_bounded_inline()
    {
        var source = new WarehouseOptions { Items = [new("a", "A"), new("b", "B")] };
        using var database = new Database(configure: services => services.AddSingleton(source));
        var enums = Choice("Inventory:Valuation", Valuation.Fifo, o => o.FromEnum<Valuation>(v => new CultureText(v.ToString())));
        var lazy = Choice<string?>("Inventory:Lazy", null, o => o.UseProvider<WarehouseOptions>("warehouses"));
        var inline = Choice("Inventory:Inline", Array.Empty<string>(), o => o.UseProvider<WarehouseOptions>().LoadInline(1), multi: true);
        database.Definitions.AddRange([enums, lazy, inline]);
        database.SignIn("admin", true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        var original = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var culture in new[] { "ar", "en", "ar" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                var definitions = await app.GetDefinitionsAsync("Choices", "G", null);
                var metadata = definitions.Single(d => d.Name == enums.Name);
                Assert.Equal("Fifo", ((JsonElement)metadata.DefaultValue!).GetString());
                Assert.Equal("Single", metadata.Options!.SelectionMode);
                Assert.Equal("Static", metadata.Options.Source);
                Assert.Equal(culture + ":Fifo", metadata.Options.Items[0].DisplayName);
                Assert.Equal("Fifo", metadata.Options.Items[0].Value.GetString());
                var dynamic = definitions.Single(d => d.Name == lazy.Name).Options!;
                Assert.Equal("Dynamic", dynamic.Source); Assert.Equal("warehouses", dynamic.SourceKey);
                Assert.False(dynamic.ItemsLoaded); Assert.True(dynamic.HasMore); Assert.Empty(dynamic.Items);
                var small = definitions.Single(d => d.Name == inline.Name).Options!;
                Assert.Equal("Multi", small.SelectionMode); Assert.True(small.ItemsLoaded); Assert.True(small.HasMore);
                Assert.Single(small.Items);
                Assert.DoesNotContain("LocalizableDisplayName", JsonSerializer.Serialize(definitions));
            }
        }
        finally { CultureInfo.CurrentUICulture = original; }
        Assert.Equal(3, source.SearchCalls); // Only the inline setting executes its source.
        Assert.All(enums.Options!.Items, item => Assert.Null(item.DisplayName)); // No mutation of shared definitions.
        await app.SetAsync(enums.Name, Value("\"Lifo\"", "G", null));
        var editor = await app.GetEditorAsync("G", null, "Choices");
        var selected = editor.Settings.Single(x => x.Definition.Name == enums.Name);
        Assert.Equal("Lifo", ((JsonElement)selected.OverrideValue!).GetString());
        Assert.NotNull(selected.Definition.Options);
        Assert.Null((await app.GetEditorAsync("G", null)).Settings.Single(x => x.Definition.Name == "Number").Definition.Options);
    }

    [Fact]
    public async Task Dynamic_sources_receive_normalized_explicit_target_and_culture_after_authorization()
    {
        var source = new WarehouseOptions { Items = [new("a", "A")] };
        var authorizer = new Mock<ISettingManagementAuthorizer>();
        authorizer.Setup(a => a.AuthorizeAsync(It.IsAny<SettingManagementResource>()))
            .Returns((SettingManagementResource resource) => resource.ProviderKey == "a"
                ? Task.FromResult(new SettingManagementAccess(true))
                : throw new RamshaErrorException((RamshaResultStatus)403, "Wrong scope"));
        using var database = new Database(authorizer: authorizer.Object, configure: services => services.AddSingleton(source));
        database.Services.GetRequiredService<IOptions<SettingsManagementOptions>>().Value.ManagerResolvers.Add(typeof(ExampleCompanyManagerResolver));
        var definition = Choice<string?>("Inventory:Targeted", null, o => o.UseProvider<WarehouseOptions>().LoadInline(1));
        definition.Providers = ["Company"]; database.Definitions.Add(definition);
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(401, () => app.GetOptionsAsync(definition.Name, "Company", "a"));
        database.SignIn("scoped-admin");
        await Error(403, () => app.GetOptionsAsync(definition.Name, "Company", "b"));
        await Error(403, () => app.LookupOptionsAsync(definition.Name, "Company", "b", [JsonSerializer.SerializeToElement("a")]));
        await Error(403, () => app.GetDefinitionsAsync("Choices", "Company", "b"));
        Assert.Empty(source.Contexts);
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
            await app.GetOptionsAsync(definition.Name, "Company", " A ", search: "A", take: 1);
            await app.SetAsync(definition.Name, Value("\"a\"", "Company", " A "));
        }
        finally { CultureInfo.CurrentUICulture = original; }
        Assert.All(source.Contexts, context =>
        {
            Assert.Equal("Company", context.ProviderName); Assert.Equal("a", context.ProviderKey);
            Assert.Equal("ar", context.Culture.Name); Assert.Same(definition, context.Definition);
        });
    }

    [Fact]
    public async Task Self_service_and_item_denials_do_not_execute_dynamic_sources()
    {
        var source = new WarehouseOptions { Items = [new("a")] };
        using var database = new Database(configure: services => services.AddSingleton(source));
        var definition = Choice<string?>("Inventory:Private", null, o => o.UseProvider<WarehouseOptions>());
        database.Definitions.Add(definition); database.SignIn("alice");
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(403, () => app.GetOptionsAsync(definition.Name, "U", null));
        await Error(403, () => app.LookupOptionsAsync(definition.Name, "U", null, [JsonSerializer.SerializeToElement("a")]));
        await Error(403, () => app.GetOptionsAsync(definition.Name, "G", null));
        Assert.Empty(source.Contexts);
        definition.IsUserEditable = true;
        await app.GetOptionsAsync(definition.Name, "U", null);
        Assert.Equal("alice", Assert.Single(source.Contexts).ProviderKey);
    }

    [Fact]
    public async Task Item_denial_filters_inline_metadata_and_denies_search_lookup_before_source_execution()
    {
        var source = new WarehouseOptions { Items = [new("a", "Private label")] };
        var authorizer = new Mock<ISettingManagementAuthorizer>();
        authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<SettingManagementResource>()))
            .Returns((SettingManagementResource resource) => resource.SettingName is not null
                ? throw new RamshaErrorException((RamshaResultStatus)403, "Denied item")
                : Task.FromResult(new SettingManagementAccess(true)));
        using var database = new Database(authorizer: authorizer.Object, configure: services => services.AddSingleton(source));
        var definition = Choice<string?>("Inventory:Restricted", null, o => o.UseProvider<WarehouseOptions>().LoadInline(1));
        database.Definitions.Add(definition); database.SignIn("delegated");
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(403, () => app.GetOptionsAsync(definition.Name, "G", null));
        await Error(403, () => app.LookupOptionsAsync(definition.Name, "G", null, [JsonSerializer.SerializeToElement("a")]));
        Assert.Empty(await app.GetDefinitionsAsync("Choices", "G", null));
        Assert.Empty((await app.GetEditorAsync("G", null, "Choices")).Settings);
        Assert.Empty(source.Contexts);
    }

    [Fact]
    public async Task Dynamic_option_changes_and_company_targets_never_share_an_implicit_catalog_cache()
    {
        var source = new WarehouseOptions();
        source.ScopedItems["a"] = [new("warehouse-a", "A")];
        source.ScopedItems["b"] = [new("warehouse-b", "B")];
        var authorizer = new Mock<ISettingManagementAuthorizer>();
        authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<SettingManagementResource>()))
            .ReturnsAsync(new SettingManagementAccess(true));
        using var database = new Database(authorizer: authorizer.Object, configure: services => services.AddSingleton(source));
        database.Services.GetRequiredService<IOptions<SettingsManagementOptions>>().Value.ManagerResolvers.Add(typeof(ExampleCompanyManagerResolver));
        var definition = Choice<string?>("Inventory:Scoped", null, o => o.UseProvider<WarehouseOptions>());
        definition.Providers = ["Company"]; database.Definitions.Add(definition); database.SignIn("admin");
        var app = database.Services.GetRequiredService<ISettingsService>();
        Assert.Equal("warehouse-a", Assert.Single((await app.GetOptionsAsync(definition.Name, "Company", "a")).Items).Value.GetString());
        Assert.Equal("warehouse-b", Assert.Single((await app.GetOptionsAsync(definition.Name, "Company", "b")).Items).Value.GetString());
        await app.SetAsync(definition.Name, Value("\"warehouse-a\"", "Company", "a"));
        await Error(400, () => app.SetAsync(definition.Name, Value("\"warehouse-a\"", "Company", "b")));
        source.ScopedItems["a"] = [new("warehouse-new", "New")];
        Assert.Equal("warehouse-new", Assert.Single((await app.GetOptionsAsync(definition.Name, "Company", "a")).Items).Value.GetString());
        await Error(400, () => app.SetAsync(definition.Name, Value("\"warehouse-a\"", "Company", "a")));
    }

    [Fact]
    public async Task Option_HTTP_routes_support_search_paging_lookup_metadata_and_no_store()
    {
        var source = new WarehouseOptions { Items = [new("a", "Alpha"), new("b", "Beta"), new("c", "Gamma")] };
        using var database = new Database(configure: services => services.AddSingleton(source));
        database.Definitions.Add(Choice<string?>("Warehouse", null, o => o.UseProvider<WarehouseOptions>()));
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
        const string path = "/api/settings/Warehouse/options?providerName=G";
        using (var denied = await client.GetAsync(path)) Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using (var denied = await client.PostAsJsonAsync("/api/settings/Warehouse/options/lookup?providerName=G", new[] { "a" }))
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        database.SignIn("admin", true);
        using (var response = await client.GetAsync(path + "&search=a&skip=1&take=1"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
            var page = (await response.Content.ReadFromJsonAsync<SettingOptionsPageDto>())!;
            Assert.True(page.HasMore); Assert.Equal("b", Assert.Single(page.Items).Value.GetString());
        }
        using (var response = await client.PostAsJsonAsync("/api/settings/Warehouse/options/lookup?providerName=G", new[] { "c", "deleted" }))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
            var selected = (await response.Content.ReadFromJsonAsync<SettingOptionDto[]>())!;
            Assert.False(selected[0].IsStale); Assert.True(selected[1].IsStale);
        }
        using (var response = await client.PostAsJsonAsync("/api/settings/Warehouse", Value("\"unknown\"", "G", null)))
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        foreach (var query in new[] { "&take=101", "&take=0", "&skip=-1" })
        {
            using var response = await client.GetAsync(path + query);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Sources_are_DI_registered_scoped_and_not_executed_while_building_definitions()
    {
        var services = new ServiceCollection().AddSettingOptionsProvider<WarehouseOptions>();
        services.AddSettingsServices();
        services.AddTransient<RuntimeOptionDefinitions>();
        services.Configure<RamshaSettingsOptions>(o => { o.DefinitionProviders.Clear(); o.DefinitionProviders.Add<RuntimeOptionDefinitions>(); });
        using var root = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        Assert.NotNull(await root.GetRequiredService<ISettingDefinitionStore>().FindAsync("RuntimeChoice"));
        using var a = root.CreateScope(); using var b = root.CreateScope();
        Assert.Same(a.ServiceProvider.GetRequiredService<WarehouseOptions>(), a.ServiceProvider.GetRequiredService<WarehouseOptions>());
        Assert.NotSame(a.ServiceProvider.GetRequiredService<WarehouseOptions>(), b.ServiceProvider.GetRequiredService<WarehouseOptions>());
    }

    public sealed class RuntimeOptionDefinitions : ISettingDefinitionProvider
    {
        public void Define(ISettingDefinitionContext context)
            => context.Setting<string?>("RuntimeChoice", null).SingleOption(o => o.UseProvider<WarehouseOptions>());
    }

    private sealed class CultureText(string name) : ILocalizableString
    {
        public string Localize(IServiceProvider services) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName + ":" + name;
    }

    public sealed class WarehouseOptions : ISettingOptionsProvider
    {
        public IReadOnlyList<SettingOption> Items { get; set; } = [];
        public Dictionary<string, IReadOnlyList<SettingOption>> ScopedItems { get; } = [];
        private IReadOnlyList<SettingOption> For(SettingOptionsContext context)
            => ScopedItems.GetValueOrDefault(context.ProviderKey ?? "") ?? Items;
        public List<SettingOptionsContext> Contexts { get; } = [];
        public int SearchCalls { get; private set; }
        public int LookupCalls { get; private set; }
        public Task<SettingOptionsPage> GetOptionsAsync(SettingOptionsContext context, SettingOptionsQuery query, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested(); Contexts.Add(context); SearchCalls++;
            var items = For(context).Where(x => query.Search is null || (x.DisplayName ?? x.Value.ToString()!)
                .Contains(query.Search, StringComparison.OrdinalIgnoreCase)).Skip(query.Skip).Take(query.Take + 1).ToArray();
            return Task.FromResult(new SettingOptionsPage(items.Take(query.Take).ToArray(), items.Length > query.Take));
        }
        public Task<IReadOnlyList<SettingOption>> GetByValuesAsync(SettingOptionsContext context, IReadOnlyList<JsonElement> values, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested(); Contexts.Add(context); LookupCalls++;
            var keys = values.Select(v => v.GetRawText()).ToHashSet(StringComparer.Ordinal);
            return Task.FromResult<IReadOnlyList<SettingOption>>(For(context).Where(item => keys.Contains(JsonSerializer.Serialize(item.Value))).ToArray());
        }
    }
}
