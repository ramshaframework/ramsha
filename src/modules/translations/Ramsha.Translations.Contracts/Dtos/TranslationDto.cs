namespace Ramsha.Translations.Contracts;

/// <summary>
/// DTO representing a single persisted translation override.
/// </summary>
public record TranslationDto(string Key, string Value, string ResourceName, string Culture);
