namespace Ramsha.Translations.Contracts;

/// <summary>
/// DTO representing a configured application language.
/// </summary>
public record LanguageDto(int Id, string Culture, string DisplayName, bool IsActive = false, bool IsDefault = false);
