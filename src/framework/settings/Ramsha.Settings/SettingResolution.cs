namespace Ramsha.Settings;

/// <summary>Presence is independent of a value such as false, zero, or an empty string.</summary>
public readonly record struct SettingResolution<T>(bool Found, T? Value);

public static class SettingValues
{
    public static void CheckType<T>(SettingDefinition definition)
    {
        if (typeof(T) != typeof(object) && typeof(T) != definition.ValueType)
            throw new RamshaErrorException((RamshaResultStatus)400, "Invalid setting value type.");
    }

    public static object? Parse(string json, SettingDefinition definition)
    {
        try { return System.Text.Json.JsonSerializer.Deserialize(json, definition.ValueType); }
        catch (System.Text.Json.JsonException)
        { throw new RamshaErrorException((RamshaResultStatus)400, "Invalid setting value."); }
        catch (NotSupportedException)
        { throw new RamshaErrorException((RamshaResultStatus)400, "Unsupported setting value type."); }
    }
}
