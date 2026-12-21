namespace Ramsha.Translations.Contracts;

/// <summary>
/// Service contract powering the translation editor views and override restore operations.
/// </summary>
public interface ITranslationEditorService
{
    /// <summary>Compares entries between a base culture and a target culture.</summary>
    Task<IRamshaResult> GetListAsync(TranslationTextQuery input)
        => throw new NotSupportedException("This editor service does not support culture comparisons.");

    /// <summary>Deletes a specific DB override so fallback localization applies again.</summary>
    Task<IRamshaResult> RestoreAsync(string resourceName, string culture, string key)
        => throw new NotSupportedException("This editor service does not support restoring overrides.");

    /// <summary>Returns merged effective values, JSON baselines, and DB overrides for the editor.</summary>
    Task<IRamshaResult> GetAsync(string resourceName, string culture, PaginationParams pagination, string? search = null);
}
