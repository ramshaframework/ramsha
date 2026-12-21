using Ramsha.Common.Domain;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Aggregate root representing a supported culture and its active/default state.
/// </summary>
public class Language : AggregateRoot<int>
{
    private Language()
    {
    }

    private Language(string culture, string displayName, bool isActive = false)
    {
        Culture = culture;
        DisplayName = displayName;
        IsActive = isActive;
    }

    internal static Language Create(string culture, string? displayName = null, bool isActive = false)
    {
        return new Language(culture, displayName ?? culture, isActive);
    }

    internal void Activate()
    {
        IsActive = true;
        RaiseEvent(new LanguageActivatedDomainEvent(this));
    }

    internal void Deactivate()
    {
        if (IsDefault)
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.CannotDeactivateTheDefaultLanguage);
        }

        IsActive = false;
        RaiseEvent(new LanguageDeactivatedDomainEvent(this));
    }

    internal void SetDefault(bool isDefault)
    {
        if (isDefault && !IsActive)
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.DefaultLanguageMustBeActive);
        }

        IsDefault = isDefault;
    }

    /// <summary>Gets the normalized BCP-47 culture name.</summary>
    public string Culture { get; private set; }

    /// <summary>Gets a value indicating whether the language is active for users.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Gets a value indicating whether this language is the system default.</summary>
    public bool IsDefault { get; private set; }

    /// <summary>Gets the display name shown for the language.</summary>
    public string DisplayName { get; private set; }
}
