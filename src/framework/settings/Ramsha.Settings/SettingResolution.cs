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
            throw new RamshaErrorException((RamshaResultStatus)400, "Invalid setting value type.");
    }

    public static object? Parse(string json, SettingDefinition definition)
    {
        try { return System.Text.Json.JsonSerializer.Deserialize(json, definition.ValueType, definition.Options is null ? null : OptionsJson); }
        catch (System.Text.Json.JsonException)
        { throw new RamshaErrorException((RamshaResultStatus)400, definition.Options is null ? "Invalid setting value." : $"Invalid value for setting '{definition.Name}': {(definition.IsEncrypted ? "[redacted]" : json)}."); }
        catch (NotSupportedException)
        { throw new RamshaErrorException((RamshaResultStatus)400, "Unsupported setting value type."); }
    }
}
