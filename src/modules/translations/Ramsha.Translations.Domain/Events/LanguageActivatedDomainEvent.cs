namespace Ramsha.Translations.Domain;

/// <summary>
/// Domain event raised when a <see cref="Language"/> is activated.
/// </summary>
public record LanguageActivatedDomainEvent(Language Language);
