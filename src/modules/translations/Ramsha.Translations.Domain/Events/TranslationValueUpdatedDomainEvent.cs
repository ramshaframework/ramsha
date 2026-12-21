namespace Ramsha.Translations.Domain;

/// <summary>
/// Domain event raised when a <see cref="Translation"/> override value is set or updated.
/// </summary>
public record TranslationValueUpdatedDomainEvent(Translation Translation);
