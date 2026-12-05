using System.ComponentModel.DataAnnotations;

namespace Ramsha.Translations.Contracts;

public sealed class SetTranslationRequest
{
    [Required] public string ResourceName { get; set; } = string.Empty;
    [Required] public string Culture { get; set; } = string.Empty;
    [Required] public string Key { get; set; } = string.Empty;
    // An empty override is valid. Null is not.
    [Required(AllowEmptyStrings = true)] public string Value { get; set; } = null!;
}
