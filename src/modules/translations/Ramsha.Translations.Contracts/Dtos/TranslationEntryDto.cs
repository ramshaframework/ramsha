namespace Ramsha.Translations.Contracts;

/// <summary>
/// Value is effective across all stores; JsonValue is the JSON-only baseline.
/// OverrideValue belongs only to the selected resource and exact culture, not an ancestor.
/// </summary>
public record TranslationEntryDto(string Key, string? Value, string? JsonValue, string? OverrideValue, bool HasOverride);
