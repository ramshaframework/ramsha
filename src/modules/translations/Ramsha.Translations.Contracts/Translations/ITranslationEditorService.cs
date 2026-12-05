namespace Ramsha.Translations.Contracts;

public interface ITranslationEditorService
{
    Task<IRamshaResult> GetListAsync(TranslationTextQuery input)
        => throw new NotSupportedException("This editor service does not support culture comparisons.");
    Task<IRamshaResult> RestoreAsync(string resourceName, string culture, string key)
        => throw new NotSupportedException("This editor service does not support restoring overrides.");

    Task<IRamshaResult> GetAsync(string resourceName, string culture, PaginationParams pagination, string? search = null);
}
