namespace Ramsha.Settings;

/// <summary>
/// Represents a named setting and its resolved value.
/// </summary>
/// <param name="Name">The logical setting name.</param>
/// <param name="Value">The resolved setting value, or <see langword="null"/> if unset.</param>
public record SettingValue(string Name, object? Value);
