using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Api;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    [Fact]
    public async Task Editor_metadata_defaults_are_compatible_and_visibility_is_not_access_or_client_exposure()
    {
        using var database = new Database();
        database.SignIn("admin", admin: true);
        var language = database.Definitions.Single(d => d.Name == "Language");
        var number = database.Definitions.Single(d => d.Name == "Number");
        language.GroupName = "Ui"; number.GroupName = "Other";
        var app = database.Services.GetRequiredService<ISettingsService>();
        var initial = (await app.GetEditorAsync("G", null)).Settings.Single(d => d.Definition.Name == "Language");
        Assert.True(initial.Definition.ShowInSettingsEditor); Assert.Null(initial.Definition.Editor);
        new SettingDefinitionBuilder(language).ShowInSettingsEditor(false).Editor("theme");
        new SettingDefinitionBuilder(number).Editor("unregistered-editor");
        var editor = await app.GetEditorAsync("G", null);
        Assert.DoesNotContain(editor.Settings, d => d.Definition.Name == "Language");
        Assert.DoesNotContain(editor.Groups, g => g.Name == "Ui");
        Assert.Equal("unregistered-editor", editor.Settings.Single(d => d.Definition.Name == "Number").Definition.Editor);
        var definition = Assert.Single(await app.GetDefinitionsAsync("Ui", "G", null));
        Assert.False(definition.ShowInSettingsEditor); Assert.Equal("theme", definition.Editor);
        Assert.True(definition.IsVisibleToClients);
        await app.SetAsync("Language", Value("\"fr\"", "G", null));
        Assert.Equal("fr", await app.GetValueAsync("Language", "G", null));
        Assert.Equal("fr", (await database.Services.GetRequiredService<IClientSettingsReader>().GetAsync())["Language"]);
        Assert.False(number.IsVisibleToClients); // Being visible in the editor does not export a setting.
        Assert.DoesNotContain("Number", (await database.Services.GetRequiredService<IClientSettingsReader>().GetAsync()).Keys);
        new SettingDefinitionBuilder(language).ShowInSettingsEditor().Editor(null);
        Assert.Null((await app.GetEditorAsync("G", null)).Settings.Single(d => d.Definition.Name == "Language").Definition.Editor);
        database.SignIn("alice");
        await Error(403, () => app.GetValueAsync("Language", "G", null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Editor_registry_keys_cannot_be_empty(string key)
        => Assert.Throws<ArgumentException>(() => new SettingDefinitionBuilder(SettingDefinition.Create("A", "")).Editor(key));

    [Fact]
    public async Task Runtime_details_preserve_resolution_order_values_filters_and_unknown_keys()
    {
        using var database = new Database(new() { ["Language"] = "config" });
        database.SignIn("alice");
        var details = database.Services.GetRequiredService<ISettingDetailedResolver>();
        var result = await details.ResolveDetailsAsync<string>("Language");
        Assert.Equal("config", result.Value); Assert.Equal("C", result.Source!.ProviderName); Assert.Null(result.Source.ProviderKey);
        await database.Manager.SetAsync<string>("Language", "", "G", null);
        result = await details.ResolveDetailsAsync<string>("Language");
        Assert.True(result.Found); Assert.Equal("", result.Value); Assert.Equal(new SettingValueSource("G", ""), result.Source);
        await database.Manager.SetAsync<string>("Language", "user", "U", "alice");
        Assert.Equal(new SettingValueSource("U", "alice"), (await details.ResolveDetailsAsync<string>("Language")).Source);
        database.Definitions[0].Providers = ["M"];
        Assert.Equal("ar", (await details.ResolveDetailsAsync<string>("Language")).Value);
        database.Definitions[0].Providers = ["Uninstalled"];
        Assert.False((await details.ResolveDetailsAsync<string>("Language")).Found);
        Assert.False((await details.ResolveDetailsAsync<string>("Missing")).Found);

        var custom = new Mock<ISettingValueResolver>();
        custom.Setup(r => r.GetProviderName()).Returns("Custom");
        custom.Setup(r => r.TryResolveAsync<int>(It.IsAny<SettingDefinition>())).ReturnsAsync(new SettingResolution<int>(true, 0));
        var providers = new Mock<ISettingValueResolverManager>(); providers.SetupGet(p => p.Resolvers).Returns([custom.Object]);
        var definitions = new Mock<ISettingDefinitionStore>(); definitions.Setup(d => d.FindAsync("N")).ReturnsAsync(SettingDefinition.Create("N", 10));
        var unknown = await new SettingResolver(definitions.Object, providers.Object).ResolveDetailsAsync<int>("N");
        Assert.True(unknown.Found); Assert.Equal(0, unknown.Value);
        Assert.Equal("Custom", unknown.Source!.ProviderName); Assert.Null(unknown.Source.ProviderKey);
    }

    [Fact]
    public async Task Effective_global_and_personal_targets_are_explicit_and_independent_of_runtime_user_values()
    {
        using var database = new Database(new() { ["Language"] = "config" });
        database.SignIn("alice", admin: true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        await database.Manager.SetAsync<string>("Language", "personal", "U", "alice");
        var global = await app.GetEffectiveAsync("Language", "G", null);
        Assert.Equal("config", global.EffectiveValue); Assert.False(global.HasOverride);
        Assert.Equal("C", global.Source!.ProviderName);
        await database.Manager.SetAsync<string>("Language", "global", "G", null);
        global = await app.GetEffectiveAsync("Language", "G", null);
        Assert.True(global.HasOverride); Assert.Equal("global", global.OverrideValue);
        Assert.Equal(new SettingEffectiveSourceDto("G", ""), global.Source);
        await Error(400, () => app.GetEffectiveAsync("Language", "U", null));
        await Error(400, () => app.GetEffectiveAsync("Language", "G", null, new("G", null)));
        await Error(400, () => app.GetEffectiveAsync("Language", "U", null, new("Company", "arbitrary")));
        database.SignIn("alice");
        var personal = await app.GetEffectiveAsync("Language", "U", null, new("G", null));
        Assert.Equal("personal", personal.EffectiveValue); Assert.True(personal.HasOverride);
        Assert.Equal(new SettingEffectiveSourceDto("U", "alice"), personal.Source);
        await app.DeleteAsync("Language", "U", null);
        personal = await app.GetEffectiveAsync("Language", "U", null, new("G", null));
        Assert.False(personal.HasOverride); Assert.Equal("global", personal.EffectiveValue);
        await Error(403, () => app.GetEffectiveAsync("Language", "U", "bob", new("G", null)));
    }

    [Fact]
    public async Task Effective_values_preserve_false_zero_empty_and_provider_filters()
    {
        using var database = new Database(); database.SignIn("admin", admin: true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        await database.Manager.SetAsync("Flag", false, "G", null);
        await database.Manager.SetAsync("Number", 0, "G", null);
        await database.Manager.SetAsync<string>("Language", "", "G", null);
        Assert.Equal(false, (await app.GetEffectiveAsync("Flag", "G", null)).EffectiveValue);
        Assert.Equal(0, (await app.GetEffectiveAsync("Number", "G", null)).EffectiveValue);
        Assert.Equal("", (await app.GetEffectiveAsync("Language", "G", null)).EffectiveValue);
        await app.DeleteAsync("Number", "G", null);
        var defaultValue = await app.GetEffectiveAsync("Number", "G", null);
        Assert.Equal(10, defaultValue.EffectiveValue); Assert.Equal("M", defaultValue.Source!.ProviderName);
        database.Definitions.Single(d => d.Name == "Number").Providers = ["G"];
        Assert.False((await app.GetEffectiveAsync("Number", "G", null)).Found);
        await Error(400, () => app.GetEffectiveAsync("Static", "G", null));
    }

    [Fact]
    public async Task Effective_sources_can_be_redacted_by_host_policy_and_secrets_are_never_decrypted()
    {
        var authorizer = new Mock<ISettingManagementAuthorizer>();
        authorizer.Setup(a => a.AuthorizeAsync(It.IsAny<SettingManagementResource>())).ReturnsAsync(new SettingManagementAccess(true));
        authorizer.Setup(a => a.AuthorizeAsync(It.Is<SettingManagementResource>(r => r.EffectiveSource != null)))
            .ThrowsAsync(new RamshaErrorException((RamshaResultStatus)403));
        using var database = new Database(authorizer: authorizer.Object); database.SignIn("admin", admin: true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        var value = await app.GetEffectiveAsync("Language", "G", null);
        Assert.True(value.Found); Assert.Equal("ar", value.EffectiveValue); Assert.Null(value.Source);
        await database.Manager.SetAsync<string>("Secret", "secret", "G", null);
        using (var db = database.Open())
        {
            var row = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Settings, s => s.Name == "Secret");
            row.Value = "invalid-ciphertext"; await db.SaveChangesAsync();
        }
        var secret = await app.GetEffectiveAsync("Secret", "G", null);
        Assert.True(secret.IsSecret); Assert.True(secret.HasOverride);
        Assert.Null(secret.Found); Assert.Null(secret.EffectiveValue); Assert.Null(secret.Source); Assert.Null(secret.OverrideValue);
    }

    [Fact]
    public async Task Effective_HTTP_action_forwards_explicit_context_and_cancellation()
    {
        var app = new Mock<ISettingsService>(); using var cancellation = new CancellationTokenSource();
        var expected = new SettingEffectiveValueDto("A", "U", "alice", false, null, null, false, null, false, true, false);
        app.Setup(a => a.GetEffectiveAsync("A", "U", "alice", new SettingEffectiveContext("Branch", "company:branch"), cancellation.Token))
            .ReturnsAsync(expected);
        var controller = new SettingsController(app.Object);
        Assert.Same(expected, await controller.GetEffectiveAsync("A", "U", "alice", "Branch", "company:branch", cancellation.Token));
        app.VerifyAll();
    }

    [Fact]
    public async Task Management_source_keys_are_unknown_for_custom_resolvers_unless_they_opt_in()
    {
        using var database = new Database(configure: services =>
            services.AddTransient<GlobalSettingManagerResolver, CustomEffectiveGlobalResolver>());
        database.SignIn("admin", admin: true);
        await database.Manager.SetAsync<string>("Language", "custom", "G", null);
        var result = await database.Services.GetRequiredService<ISettingsService>().GetEffectiveAsync("Language", "G", null);
        Assert.Equal("custom", result.EffectiveValue);
        Assert.Equal("G", result.Source!.ProviderName); Assert.Null(result.Source.ProviderKey);
    }

    private sealed class CustomEffectiveGlobalResolver(ISettingManagerStore store) : GlobalSettingManagerResolver(store);

    [Fact]
    public async Task Effective_reads_reject_anonymous_calls_and_honor_pre_cancelled_requests()
    {
        using var database = new Database(); var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(401, () => app.GetEffectiveAsync("Language", "G", null));
        database.SignIn("admin", admin: true);
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => app.GetEffectiveAsync("Language", "G", null,
            cancellationToken: cancellation.Token));
    }

    [Fact]
    public async Task Existing_validators_check_JSON_strings_at_service_manager_and_store_boundaries()
    {
        var calls = 0;
        var validator = new Mock<ISettingValueValidator>();
        validator.Setup(v => v.ValidateAsync(It.Is<SettingDefinition>(d => d.Name == "Language"), It.IsAny<object>(), "G", ""))
            .Returns((SettingDefinition definition, object value, string providerName, string? providerKey) =>
            {
                calls++;
                try
                {
                    using var json = JsonDocument.Parse((string)value);
                    if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("mode", out _))
                        throw new JsonException();
                }
                catch (JsonException) { throw new RamshaErrorException((RamshaResultStatus)400); }
                return Task.CompletedTask;
            });
        using var database = new Database(configure: services => services.AddSingleton(validator.Object));
        database.SignIn("admin", admin: true); var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(400, () => app.SetAsync("Language", Value(JsonSerializer.Serialize("not-json"), "G", null)));
        await Error(400, () => database.Manager.SetAsync<string>("Language", "{}", "G", null));
        await Error(400, () => database.Store.SetAsync<string>(database.Definitions[0], "[]", "G", ""));
        await database.Manager.SetAsync<string>("Language", "{\"mode\":\"dark\"}", "G", null);
        Assert.True(calls >= 5); // Both manager and store may validate the same write.
        await app.DeleteAsync("Language", "G", null);
        Assert.Equal("ar", await app.GetValueAsync("Language", "G", null));
    }
}
