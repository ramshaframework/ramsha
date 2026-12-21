namespace Ramsha.Translations.Contracts;

/// <summary>
/// DTO describing a registered localization resource and its backing stores.
/// </summary>
public record LocalizationResourceDto(string Name, List<string> Stores);
