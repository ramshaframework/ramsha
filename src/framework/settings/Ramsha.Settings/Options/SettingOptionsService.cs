using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Settings;

/// <summary>
/// No cross-request cache: dynamic catalogs may be security/scope/culture dependent.
/// Providers can own caching and invalidate it with their source data.
/// </summary>
/// <param name="services">Optional service provider used to resolve dynamic providers and localize static labels.</param>
public sealed class SettingOptionsService(IServiceProvider? services = null) : ISettingOptionsService
{
    private static SettingOptionsDefinition Options(SettingDefinition definition)
    {
        if (definition.Options is null)
        {
            throw SettingValidationErrors.Invalid("Settings:NoOptions", definition.Name);
        }

        SettingOptionRules.ValidateDefinition(definition);
        return definition.Options;
    }

    private ISettingOptionsProvider Provider(SettingOptionsDefinition options)
        => (ISettingOptionsProvider)(services?.GetRequiredService(options.ProviderType!)
            ?? throw new InvalidOperationException($"Register setting options provider '{options.SourceKey}' in DI."));

    private static SettingOptionsContext Context(SettingDefinition definition, string providerName, string? providerKey)
        => new(definition, providerName, providerKey, CultureInfo.CurrentUICulture);

    /// <inheritdoc />
    public async Task<SettingOptionsPage> GetAsync(
        SettingDefinition definition,
        string providerName,
        string? providerKey,
        SettingOptionsQuery query,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = Options(definition);
        if (query.Skip < 0 || query.Take < 1 || query.Take > SettingOptionRules.MaxPageSize || query.Search?.Length > 200)
        {
            throw SettingValidationErrors.Invalid("Settings:InvalidOptionsQuery");
        }

        if (options.Source == SettingOptionsSource.Dynamic)
        {
            var page = await Provider(options).GetOptionsAsync(Context(definition, providerName, providerKey), query, cancellationToken);
            if (page.Items.Count > query.Take)
            {
                throw new InvalidOperationException("Options provider exceeded the requested page size.");
            }

            return page with { Items = SettingOptionRules.Normalize(definition, page.Items) };
        }

        var items = SettingOptionRules.Normalize(definition, options.Items)
            .Where(x => string.IsNullOrEmpty(query.Search)
                || (x.LocalizableDisplayName?.Localize(services!) ?? x.DisplayName ?? x.Value.ToString()!)
                    .Contains(query.Search, StringComparison.CurrentCultureIgnoreCase))
            .Skip(query.Skip)
            .Take(query.Take + 1)
            .ToArray();

        return new(items.Take(query.Take).ToArray(), items.Length > query.Take);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SettingOption>> LookupAsync(
        SettingDefinition definition,
        string providerName,
        string? providerKey,
        IReadOnlyList<JsonElement> values,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = Options(definition);
        if (values.Count > SettingOptionRules.MaxSelectionCount)
        {
            throw SettingValidationErrors.Invalid("Settings:TooManyLookupValues");
        }

        var canonical = values
            .Select(value => SettingOptionRules.CanonicalValue(definition, value))
            .DistinctBy(value => value.GetRawText(), StringComparer.Ordinal)
            .ToArray();

        if (canonical.Length == 0)
        {
            return [];
        }

        var raw = options.Source == SettingOptionsSource.Static
            ? options.Items
            : await Provider(options).GetByValuesAsync(Context(definition, providerName, providerKey), canonical, cancellationToken);

        var found = SettingOptionRules.Normalize(definition, raw)
            .ToDictionary(x => ((JsonElement)x.Value).GetRawText(), StringComparer.Ordinal);

        // Never return unsolicited options from a lookup. Unknown/restricted IDs
        // reveal only the supplied value, not a label fetched outside the target.
        return canonical
            .Select(value => found.GetValueOrDefault(value.GetRawText())
                ?? (SettingOptionRules.IsEmptyAllowed(definition, value)
                    ? new SettingOption(value, "")
                    : new SettingOption(value, value.ToString(), IsEnabled: false) { IsStale = true }))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task ValidateAsync(
        SettingDefinition definition,
        object? value,
        string providerName,
        string? providerKey,
        CancellationToken cancellationToken = default)
    {
        if (definition.Options is null || value is null)
        {
            return; // Null is always reset, not a stored option.
        }

        Options(definition);
        var values = SettingOptionRules.Selected(definition, value);
        var lookup = values.Where(v => !SettingOptionRules.IsEmptyAllowed(definition, v)).ToArray();
        var allowed = await LookupAsync(definition, providerName, providerKey, lookup, cancellationToken);
        SettingOptionRules.RequireAllowed(definition, values, allowed.Where(x => !x.IsStale).ToArray());
    }
}
