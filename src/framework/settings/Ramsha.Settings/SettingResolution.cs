using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ramsha.Settings;

/// <summary>
/// Presence is independent of a value such as <see langword="false"/>, zero, or an empty string.
/// </summary>
/// <typeparam name="T">The resolved value type.</typeparam>
/// <param name="Found">Whether the provider had an explicit value for the setting.</param>
/// <param name="Value">The resolved value when <paramref name="Found"/> is <see langword="true"/>.</param>
public readonly record struct SettingResolution<T>(bool Found, T? Value);

/// <summary>
/// Serialization, transport projection, parsing, and runtime type checks for setting values.
/// </summary>
public static class SettingValues
{
    internal static JsonSerializerOptions OptionsJson { get; } = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Existing non-option serialization is unchanged. Option enums use stable string names.
    /// </summary>
    /// <param name="value">The setting value to serialize.</param>
    /// <param name="definition">The owning setting definition.</param>
    public static string Serialize(object? value, SettingDefinition definition)
        => JsonSerializer.Serialize(
            value,
            definition.ValueType,
            definition.Options is null ? null : OptionsJson);

    /// <summary>
    /// Projects option setting values to canonical JSON elements for transport; leaves ordinary values unchanged.
    /// </summary>
    /// <param name="value">The setting value to project.</param>
    /// <param name="definition">The owning setting definition.</param>
    public static object? ForTransport(object? value, SettingDefinition definition)
        => value is null || definition.Options is null
            ? value
            : JsonSerializer.SerializeToElement(value, definition.ValueType, OptionsJson);

    /// <summary>
    /// Validates that <typeparamref name="T"/> is either <see cref="object"/> or exactly matches <see cref="SettingDefinition.ValueType"/>.
    /// </summary>
    /// <typeparam name="T">The requested CLR type.</typeparam>
    /// <param name="definition">The target setting definition.</param>
    public static void CheckType<T>(SettingDefinition definition)
    {
        if (typeof(T) != typeof(object) && typeof(T) != definition.ValueType)
        {
            throw SettingValidationErrors.Invalid("Settings:InvalidValueType");
        }
    }

    /// <summary>
    /// Deserializes a JSON string according to <paramref name="definition"/>'s value type and option settings.
    /// </summary>
    /// <param name="json">The raw JSON payload.</param>
    /// <param name="definition">The target setting definition.</param>
    public static object? Parse(string json, SettingDefinition definition)
    {
        try
        {
            return JsonSerializer.Deserialize(
                json,
                definition.ValueType,
                definition.Options is null ? null : OptionsJson);
        }
        catch (JsonException)
        {
            throw SettingValidationErrors.Invalid("Settings:InvalidValue", definition.Name);
        }
        catch (NotSupportedException)
        {
            throw SettingValidationErrors.Invalid("Settings:UnsupportedValueType");
        }
    }
}
