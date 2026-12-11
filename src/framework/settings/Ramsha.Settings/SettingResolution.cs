namespace Ramsha.Settings;

/// <summary>Presence is independent of a value such as false, zero, or an empty string.</summary>
public readonly record struct SettingResolution<T>(bool Found, T? Value);

public static class SettingValues
{
    internal static System.Text.Json.JsonSerializerOptions OptionsJson { get; } = new()
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    /// <summary>Existing non-option serialization is unchanged. Option enums use stable names.</summary>
    public static string Serialize(object? value, SettingDefinition definition)
        => System.Text.Json.JsonSerializer.Serialize(value, definition.ValueType,
            definition.Options is null ? null : OptionsJson);

    public static object? ForTransport(object? value, SettingDefinition definition)
        => value is null || definition.Options is null ? value
            : System.Text.Json.JsonSerializer.SerializeToElement(value, definition.ValueType, OptionsJson);

    public static void CheckType<T>(SettingDefinition definition)
    {
        if (typeof(T) != typeof(object) && typeof(T) != definition.ValueType)
            throw SettingValidationErrors.Invalid("Settings:InvalidValueType");
    }

    public static object? Parse(string json, SettingDefinition definition)
    {
        try { return System.Text.Json.JsonSerializer.Deserialize(json, definition.ValueType, definition.Options is null ? null : OptionsJson); }
        catch (System.Text.Json.JsonException)
        { throw SettingValidationErrors.Invalid("Settings:InvalidValue", definition.Name); }
        catch (NotSupportedException)
        { throw SettingValidationErrors.Invalid("Settings:UnsupportedValueType"); }
    }
}
