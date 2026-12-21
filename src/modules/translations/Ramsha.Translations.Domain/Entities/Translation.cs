using Ramsha.Common.Domain;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Aggregate root storing a single dynamic localization override for a resource, culture, and key.
/// </summary>
public class Translation : AggregateRoot<int>
{
    private Translation()
    {
    }

    /// <summary>Initializes a new <see cref="Translation"/> entry.</summary>
    public Translation(string key, string resourceName, string culture)
    {
        ResourceName = resourceName;
        Culture = culture;
        Key = key;
    }

    /// <summary>Updates the override value and raises <see cref="TranslationValueUpdatedDomainEvent"/>.</summary>
    public void SetValue(string value)
    {
        Value = value;
        RaiseEvent(new TranslationValueUpdatedDomainEvent(this));
    }

    /// <summary>Gets the localization resource name.</summary>
    public string ResourceName { get; private set; } = default!;

    /// <summary>Gets the normalized culture code.</summary>
    public string Culture { get; private set; } = default!;

    /// <summary>Gets the localization entry key.</summary>
    public string Key { get; private set; } = default!;

    /// <summary>Gets the overridden localized text value.</summary>
    public string Value { get; private set; } = default!;
}
