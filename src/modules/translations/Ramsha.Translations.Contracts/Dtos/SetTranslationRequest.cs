using Ramsha.Localization;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Contracts;

/// <summary>
/// Request payload for saving a dynamic translation override entry.
/// </summary>
public sealed class SetTranslationRequest
{
    /// <summary>Gets or sets the target localization resource name.</summary>
    [LocalizedRequired<RamshaTranslationsResource>]
    public string ResourceName { get; set; } = string.Empty;

    /// <summary>Gets or sets the target culture code.</summary>
    [LocalizedRequired<RamshaTranslationsResource>]
    public string Culture { get; set; } = string.Empty;

    /// <summary>Gets or sets the localization entry key.</summary>
    [LocalizedRequired<RamshaTranslationsResource>]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets the translated override value (empty string allowed, null disallowed).</summary>
    // An empty override is valid. Null is not.
    [LocalizedRequired<RamshaTranslationsResource>(AllowEmptyStrings = true)]
    public string Value { get; set; } = null!;
}
