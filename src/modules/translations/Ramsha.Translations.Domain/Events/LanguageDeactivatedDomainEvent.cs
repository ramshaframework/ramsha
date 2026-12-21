namespace Ramsha.Translations.Domain;

/// <summary>
/// Domain event raised when a <see cref="Language"/> is deactivated.
/// </summary>
public record LanguageDeactivatedDomainEvent(Language Language);
