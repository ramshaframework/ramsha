using System.Collections;
using System.Text.Json;

namespace Ramsha.Settings;

/// <summary>Shared definition, shape and canonical-value rules for option settings.</summary>
public static class SettingOptionRules
{
    public const int MaxPageSize = 100;
    public const int MaxSelectionCount = 256;

    public static Type ElementType(SettingDefinition definition)
    {
        var type = definition.ValueType;
        if (definition.Options?.SelectionMode == SettingSelectionMode.Multi)
        {
            if (type.IsArray && type.GetArrayRank() == 1) type = type.GetElementType()!;
            else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) type = type.GetGenericArguments()[0];
            else throw new InvalidOperationException($"Multi-option setting '{definition.Name}' must use T[] or List<T>.");
            if (Nullable.GetUnderlyingType(type) is not null)
                throw new InvalidOperationException($"Multi-option setting '{definition.Name}' cannot contain nullable elements.");
        }
        return Nullable.GetUnderlyingType(type) ?? type;
    }

    public static void ValidateDefinition(SettingDefinition definition)
    {
        var options = definition.Options;
        if (options is null) return;
        if (!Enum.IsDefined(options.SelectionMode)) throw new InvalidOperationException("Unknown setting selection mode.");
        var type = ElementType(definition);
        if (!(type.IsEnum || type == typeof(string) || type == typeof(Guid) || type == typeof(bool)
            || type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort)
            || type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong)))
            throw new InvalidOperationException($"Setting '{definition.Name}' options require stable string, GUID, enum, boolean or integer values.");
        if (options.AllowEmpty && (options.SelectionMode != SettingSelectionMode.Single || type != typeof(string)))
            throw new InvalidOperationException($"AllowEmpty is only valid for string single-option setting '{definition.Name}'.");
        if (options.InlineLimit < 0 || options.InlineLimit > MaxPageSize)
            throw new InvalidOperationException("Invalid inline setting options limit.");
        if (options.ProviderType is not null)
        {
            if (!typeof(ISettingOptionsProvider).IsAssignableFrom(options.ProviderType) || options.ProviderType.ContainsGenericParameters
                || options.Items.Count > 0 || string.IsNullOrWhiteSpace(options.SourceKey))
                throw new InvalidOperationException($"Invalid dynamic options source for '{definition.Name}'.");
        }
        var items = Normalize(definition, options.Items);
        if (definition.DefaultValue is null) return;
        var selected = Selected(definition, definition.DefaultValue);
        // Never invoke runtime providers while building the singleton catalog.
        if (options.Source == SettingOptionsSource.Static)
            RequireAllowed(definition, selected, items);
    }

    public static JsonElement CanonicalValue(SettingDefinition definition, object value)
    {
        var type = ElementType(definition);
        try
        {
            var json = value is JsonElement element ? element.GetRawText()
                : JsonSerializer.Serialize(value, value.GetType(), SettingValues.OptionsJson);
            var typed = JsonSerializer.Deserialize(json, type, SettingValues.OptionsJson);
            if (typed is null) throw Invalid(definition, "null");
            return JsonSerializer.SerializeToElement(typed, type, SettingValues.OptionsJson);
        }
        catch (JsonException) { throw Invalid(definition, value.ToString()); }
        catch (NotSupportedException) { throw Invalid(definition, value.ToString()); }
    }

    public static IReadOnlyList<JsonElement> Selected(SettingDefinition definition, object value)
    {
        IEnumerable<object?> values = definition.Options!.SelectionMode == SettingSelectionMode.Multi
            ? value is IEnumerable sequence && value is not string ? sequence.Cast<object?>()
                : throw Invalid(definition, value.ToString())
            : [value];
        var selected = new List<JsonElement>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in values)
        {
            if (selected.Count >= MaxSelectionCount) throw Invalid(definition, "too many selected values");
            if (item is null) throw Invalid(definition, "null element");
            var canonical = CanonicalValue(definition, item);
            if (!keys.Add(canonical.GetRawText())) throw Invalid(definition, $"duplicate {canonical.GetRawText()}");
            selected.Add(canonical);
        }
        return selected;
    }

    public static IReadOnlyList<SettingOption> Normalize(SettingDefinition definition, IReadOnlyList<SettingOption> items)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        return items.Select(item =>
        {
            var value = CanonicalValue(definition, item.Value);
            if (!keys.Add(value.GetRawText()))
                throw new InvalidOperationException($"Duplicate option '{value}' for setting '{definition.Name}'.");
            return item with { Value = value, IsStale = false };
        }).OrderBy(x => x.Order).ToArray();
    }

    public static void RequireAllowed(SettingDefinition definition, IReadOnlyList<JsonElement> values,
        IReadOnlyList<SettingOption> allowed)
    {
        var keys = allowed.Where(x => x.IsEnabled).Select(x => ((JsonElement)x.Value).GetRawText()).ToHashSet(StringComparer.Ordinal);
        foreach (var value in values)
        {
            if (IsEmptyAllowed(definition, value)) continue;
            if (!keys.Contains(value.GetRawText())) throw Invalid(definition, value.GetRawText());
        }
    }

    public static bool IsEmptyAllowed(SettingDefinition definition, JsonElement value)
        => definition.Options!.AllowEmpty && value.ValueKind == JsonValueKind.String && value.GetString() == "";

    public static RamshaErrorException Invalid(SettingDefinition definition, string? value)
        => new((RamshaResultStatus)400, $"Invalid option for setting '{definition.Name}': {(definition.IsEncrypted ? "[redacted]" : value)}.");
}
