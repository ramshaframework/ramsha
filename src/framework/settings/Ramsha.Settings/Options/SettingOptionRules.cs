using System.Collections;
using System.Text.Json;

namespace Ramsha.Settings;

/// <summary>
/// Shared definition, shape, and canonical-value rules for option settings.
/// </summary>
public static class SettingOptionRules
{
    /// <summary>
    /// Maximum number of options returned per page by dynamic or static option queries.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Maximum number of selected or looked-up values allowed in a single operation.
    /// </summary>
    public const int MaxSelectionCount = 256;

    /// <summary>
    /// Returns the underlying non-nullable element type for single- or multi-option settings.
    /// </summary>
    /// <param name="definition">The setting definition to inspect.</param>
    public static Type ElementType(SettingDefinition definition)
    {
        var type = definition.ValueType;
        if (definition.Options?.SelectionMode == SettingSelectionMode.Multi)
        {
            if (type.IsArray && type.GetArrayRank() == 1)
            {
                type = type.GetElementType()!;
            }
            else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                type = type.GetGenericArguments()[0];
            }
            else
            {
                throw new InvalidOperationException($"Multi-option setting '{definition.Name}' must use T[] or List<T>.");
            }

            if (Nullable.GetUnderlyingType(type) is not null)
            {
                throw new InvalidOperationException($"Multi-option setting '{definition.Name}' cannot contain nullable elements.");
            }
        }

        return Nullable.GetUnderlyingType(type) ?? type;
    }

    /// <summary>
    /// Validates option metadata, element type compatibility, static option items, and default value.
    /// </summary>
    /// <param name="definition">The setting definition to validate.</param>
    public static void ValidateDefinition(SettingDefinition definition)
    {
        var options = definition.Options;
        if (options is null)
        {
            return;
        }

        if (!Enum.IsDefined(options.SelectionMode))
        {
            throw new InvalidOperationException("Unknown setting selection mode.");
        }

        var type = ElementType(definition);
        if (!(type.IsEnum || type == typeof(string) || type == typeof(Guid) || type == typeof(bool)
            || type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort)
            || type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong)))
        {
            throw new InvalidOperationException(
                $"Setting '{definition.Name}' options require stable string, GUID, enum, boolean or integer values.");
        }

        if (options.AllowEmpty && (options.SelectionMode != SettingSelectionMode.Single || type != typeof(string)))
        {
            throw new InvalidOperationException(
                $"AllowEmpty is only valid for string single-option setting '{definition.Name}'.");
        }

        if (options.InlineLimit < 0 || options.InlineLimit > MaxPageSize)
        {
            throw new InvalidOperationException("Invalid inline setting options limit.");
        }

        if (options.ProviderType is not null)
        {
            if (!typeof(ISettingOptionsProvider).IsAssignableFrom(options.ProviderType)
                || options.ProviderType.ContainsGenericParameters
                || options.Items.Count > 0
                || string.IsNullOrWhiteSpace(options.SourceKey))
            {
                throw new InvalidOperationException($"Invalid dynamic options source for '{definition.Name}'.");
            }
        }

        var items = Normalize(definition, options.Items);
        if (definition.DefaultValue is null)
        {
            return;
        }

        var selected = Selected(definition, definition.DefaultValue);
        // Never invoke runtime providers while building the singleton catalog.
        if (options.Source == SettingOptionsSource.Static)
        {
            RequireAllowed(definition, selected, items);
        }
    }

    /// <summary>
    /// Converts a candidate option value to its canonical <see cref="JsonElement"/> representation.
    /// </summary>
    /// <param name="definition">The owning setting definition.</param>
    /// <param name="value">The value to canonicalize.</param>
    public static JsonElement CanonicalValue(SettingDefinition definition, object value)
    {
        var type = ElementType(definition);
        try
        {
            var json = value is JsonElement element
                ? element.GetRawText()
                : JsonSerializer.Serialize(value, value.GetType(), SettingValues.OptionsJson);
            var typed = JsonSerializer.Deserialize(json, type, SettingValues.OptionsJson);
            if (typed is null)
            {
                throw Invalid(definition, "null");
            }

            return JsonSerializer.SerializeToElement(typed, type, SettingValues.OptionsJson);
        }
        catch (JsonException)
        {
            throw Invalid(definition, value.ToString());
        }
        catch (NotSupportedException)
        {
            throw Invalid(definition, value.ToString());
        }
    }

    /// <summary>
    /// Extracts, canonicalizes, and deduplicates the selected option value(s) from <paramref name="value"/>.
    /// </summary>
    /// <param name="definition">The owning setting definition.</param>
    /// <param name="value">A single option value or enumerable of values for multi-option settings.</param>
    public static IReadOnlyList<JsonElement> Selected(SettingDefinition definition, object value)
    {
        IEnumerable<object?> values = definition.Options!.SelectionMode == SettingSelectionMode.Multi
            ? value is IEnumerable sequence && value is not string
                ? sequence.Cast<object?>()
                : throw Invalid(definition, value.ToString())
            : [value];

        var selected = new List<JsonElement>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in values)
        {
            if (selected.Count >= MaxSelectionCount)
            {
                throw Invalid(definition, "too many selected values");
            }

            if (item is null)
            {
                throw Invalid(definition, "null element");
            }

            var canonical = CanonicalValue(definition, item);
            if (!keys.Add(canonical.GetRawText()))
            {
                throw Invalid(definition, $"duplicate {canonical.GetRawText()}");
            }

            selected.Add(canonical);
        }

        return selected;
    }

    /// <summary>
    /// Canonicalizes option values, rejects duplicates, clears stale flags, and sorts options by <see cref="SettingOption.Order"/>.
    /// </summary>
    /// <param name="definition">The owning setting definition.</param>
    /// <param name="items">The raw option entries to normalize.</param>
    public static IReadOnlyList<SettingOption> Normalize(SettingDefinition definition, IReadOnlyList<SettingOption> items)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        return items.Select(item =>
            {
                var value = CanonicalValue(definition, item.Value);
                if (!keys.Add(value.GetRawText()))
                {
                    throw new InvalidOperationException($"Duplicate option '{value}' for setting '{definition.Name}'.");
                }

                return item with { Value = value, IsStale = false };
            })
            .OrderBy(x => x.Order)
            .ToArray();
    }

    /// <summary>
    /// Ensures every selected value is either an allowed empty string or matches an enabled option in <paramref name="allowed"/>.
    /// </summary>
    /// <param name="definition">The owning setting definition.</param>
    /// <param name="values">The canonical selected values to verify.</param>
    /// <param name="allowed">The available option definitions.</param>
    public static void RequireAllowed(
        SettingDefinition definition,
        IReadOnlyList<JsonElement> values,
        IReadOnlyList<SettingOption> allowed)
    {
        var keys = allowed
            .Where(x => x.IsEnabled)
            .Select(x => ((JsonElement)x.Value).GetRawText())
            .ToHashSet(StringComparer.Ordinal);

        foreach (var value in values)
        {
            if (IsEmptyAllowed(definition, value))
            {
                continue;
            }

            if (!keys.Contains(value.GetRawText()))
            {
                throw Invalid(definition, value.GetRawText());
            }
        }
    }

    /// <summary>
    /// Checks whether the empty string is explicitly permitted for <paramref name="definition"/>.
    /// </summary>
    /// <param name="definition">The owning setting definition.</param>
    /// <param name="value">The canonical JSON value to check.</param>
    public static bool IsEmptyAllowed(SettingDefinition definition, JsonElement value)
        => definition.Options!.AllowEmpty && value.ValueKind == JsonValueKind.String && value.GetString() == "";

    /// <summary>
    /// Creates a localized validation exception indicating an invalid option selection, redacting encrypted values.
    /// </summary>
    /// <param name="definition">The owning setting definition.</param>
    /// <param name="value">The offending value text.</param>
    public static RamshaErrorException Invalid(SettingDefinition definition, string? value)
        => SettingValidationErrors.Invalid("Settings:InvalidOption", definition.Name, definition.IsEncrypted ? "[redacted]" : value);
}
