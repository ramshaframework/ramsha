

namespace Ramsha.Translations.Contracts
{
    public record LanguageDto(int Id, string Culture, string DisplayName, bool IsActive = false, bool IsDefault = false);
}
