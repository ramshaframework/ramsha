using Ramsha.Translations.Shared;
using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;

namespace Ramsha.Translations.Contracts;

public sealed class SetTranslationRequest
{
    [LocalizedRequired<RamshaTranslationsResource>] public string ResourceName { get; set; } = string.Empty;
    [LocalizedRequired<RamshaTranslationsResource>] public string Culture { get; set; } = string.Empty;
    [LocalizedRequired<RamshaTranslationsResource>] public string Key { get; set; } = string.Empty;
    // An empty override is valid. Null is not.
    [LocalizedRequired<RamshaTranslationsResource>(AllowEmptyStrings = true)] public string Value { get; set; } = null!;
}
