using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Settings;

namespace Ramsha.Tests;

public class SettingOptionValidationTests
{
    [Fact]
    public async Task Manual_options_localize_fallback_text_and_respect_order_search_and_disabled_state()
    {
        var definition = SettingDefinition.Create("Manual", "a");
        new SettingDefinitionBuilder(definition).SingleOption(o => o
            .Add("b", "Beta", "Disabled choice", order: 2, isEnabled: false)
            .Add("a", "Alpha", "Enabled choice", order: 1));
        using var services = new ServiceCollection().BuildServiceProvider();
        var options = new SettingOptionsService(services);
        var page = await options.GetAsync(definition, "G", "", new(Take: 1));
        Assert.True(page.HasMore); Assert.Equal("Alpha", Assert.Single(page.Items).DisplayName);
        var search = await options.GetAsync(definition, "G", "", new("Beta"));
        Assert.False(Assert.Single(search.Items).IsEnabled);
        Assert.Equal("Disabled choice", search.Items[0].Description);
        await options.ValidateAsync(definition, "a", "G", "");
        await Assert.ThrowsAsync<RamshaErrorException>(() => options.ValidateAsync(definition, "b", "G", ""));
        var lookup = await options.LookupAsync(definition, "G", "", [JsonSerializer.SerializeToElement("a"), JsonSerializer.SerializeToElement("a")]);
        Assert.Single(lookup);
    }

    [Fact]
    public void Invalid_definition_shapes_and_duplicate_options_fail_early()
    {
        Assert.Throws<InvalidOperationException>(() => new SettingDefinitionBuilder(SettingDefinition.Create("BadMulti", 1))
            .MultiOption(o => o.Add(1)));
        Assert.Throws<InvalidOperationException>(() => new SettingDefinitionBuilder(SettingDefinition.Create("BadType", DateTime.UtcNow))
            .SingleOption(o => o.Add(DateTime.UtcNow)));
        Assert.Throws<InvalidOperationException>(() => new SettingDefinitionBuilder(SettingDefinition.Create("Duplicate", "a"))
            .SingleOption(o => o.Add("a").Add("a")));
        Assert.Throws<InvalidOperationException>(() => new SettingDefinitionBuilder(SettingDefinition.Create("EmptyFlag", 1))
            .SingleOption(o => o.Add(1).AllowEmpty()));
        Assert.Throws<RamshaErrorException>(() => new SettingDefinitionBuilder(SettingDefinition.Create("BadDefault", "absent"))
            .SingleOption(o => o.Add("a")));
        Assert.Throws<RamshaErrorException>(() => new SettingDefinitionBuilder(SettingDefinition.Create("DisabledDefault", "a"))
            .SingleOption(o => o.Add("a", isEnabled: false)));
        Assert.Throws<InvalidOperationException>(() => new SettingDefinitionBuilder(SettingDefinition.Create<string>("Mixed"))
            .SingleOption(o => o.Add("a").UseProvider<SettingsTests.WarehouseOptions>()));
    }

    [Fact]
    public async Task Missing_dynamic_registration_fails_closed_and_empty_or_reset_does_not_query_source()
    {
        var definition = SettingDefinition.Create("Dynamic", Array.Empty<string>());
        new SettingDefinitionBuilder(definition).MultiOption(o => o.UseProvider<SettingsTests.WarehouseOptions>());
        var options = new SettingOptionsService();
        await options.ValidateAsync(definition, null, "G", "");
        await options.ValidateAsync(definition, Array.Empty<string>(), "G", "");
        await Assert.ThrowsAsync<InvalidOperationException>(() => options.ValidateAsync(definition, new[] { "a" }, "G", ""));
    }

    [Fact]
    public async Task Multi_limits_and_cancellation_are_enforced_before_dynamic_queries()
    {
        var definition = SettingDefinition.Create("Many", Array.Empty<string>());
        new SettingDefinitionBuilder(definition).MultiOption(o => o.UseProvider<SettingsTests.WarehouseOptions>());
        var source = new SettingsTests.WarehouseOptions();
        using var services = new ServiceCollection().AddSingleton(source).BuildServiceProvider();
        var options = new SettingOptionsService(services);
        await Assert.ThrowsAsync<RamshaErrorException>(() => options.ValidateAsync(definition,
            Enumerable.Range(0, 257).Select(x => x.ToString()).ToArray(), "G", ""));
        await Assert.ThrowsAsync<RamshaErrorException>(() => options.LookupAsync(definition, "G", "",
            Enumerable.Range(0, 257).Select(x => JsonSerializer.SerializeToElement(x.ToString())).ToArray()));
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => options.GetAsync(definition, "G", "", new(), cancelled.Token));
        Assert.Empty(source.Contexts);
    }

    public interface IRuntimeOptions : ISettingOptionsProvider { }
    public sealed class RuntimeOptions : IRuntimeOptions
    {
        public Task<SettingOptionsPage> GetOptionsAsync(SettingOptionsContext context, SettingOptionsQuery query,
            CancellationToken cancellationToken = default) => Task.FromResult(new SettingOptionsPage([new("allowed")]));
        public Task<IReadOnlyList<SettingOption>> GetByValuesAsync(SettingOptionsContext context,
            IReadOnlyList<JsonElement> values, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SettingOption>>([new("allowed")]);
    }

    [Fact]
    public async Task Contracts_owned_source_interface_resolves_implementation_without_reverse_dependency()
    {
        var definition = SettingDefinition.Create<string>("InterfaceSource");
        new SettingDefinitionBuilder(definition).SingleOption(o => o.UseProvider<IRuntimeOptions>("runtime"));
        using var root = new ServiceCollection().AddSettingOptionsProvider<IRuntimeOptions, RuntimeOptions>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = root.CreateScope();
        var options = new SettingOptionsService(scope.ServiceProvider);
        Assert.Single((await options.GetAsync(definition, "G", "", new())).Items);
        await options.ValidateAsync(definition, "allowed", "G", "");
        var unknown = Assert.Single(await options.LookupAsync(definition, "G", "", [JsonSerializer.SerializeToElement("missing")]));
        Assert.True(unknown.IsStale);
        Assert.Equal("missing", ((JsonElement)unknown.Value).GetString());
        await Assert.ThrowsAsync<RamshaErrorException>(() => options.ValidateAsync(definition, "missing", "G", ""));
    }

    [Fact]
    public async Task String_backed_enum_definitions_use_names_without_changing_the_declared_CLR_type()
    {
        var definition = SettingDefinition.Create("StringEnum", "Fifo");
        new SettingDefinitionBuilder(definition).SingleOption(o => o.FromEnum<SettingsTests.Valuation>());
        var options = new SettingOptionsService();
        await options.ValidateAsync(definition, "Lifo", "G", "");
        Assert.Equal("Lifo", SettingValues.Parse("\"Lifo\"", definition));
        await Assert.ThrowsAsync<RamshaErrorException>(() => options.ValidateAsync(definition, "missing", "G", ""));
    }

    [Fact]
    public void Ordinary_setting_serialization_stays_unchanged_and_option_errors_redact_secrets()
    {
        var ordinary = SettingDefinition.Create("OrdinaryEnum", SettingsTests.Valuation.Fifo);
        Assert.Equal("1", SettingValues.Serialize(SettingsTests.Valuation.Fifo, ordinary));
        var secret = SettingDefinition.Create<string>("SecretChoice");
        new SettingDefinitionBuilder(secret).SingleOption(o => o.Add("known"));
        secret.IsEncrypted = true;
        var error = Assert.Throws<RamshaErrorException>(() => SettingValues.Parse("not-json-secret", secret));
        Assert.DoesNotContain("not-json-secret", string.Join(" ", error.LocalizationArguments!));
        Assert.Contains("SecretChoice", error.LocalizationArguments!);
    }
}
