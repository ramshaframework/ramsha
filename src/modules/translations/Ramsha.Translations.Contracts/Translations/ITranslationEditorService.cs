namespace Ramsha.Translations.Contracts;

public interface ITranslationEditorService
{
    Task<IRamshaResult> GetAsync(string resourceName, string culture, PaginationParams pagination, string? search = null);
}
