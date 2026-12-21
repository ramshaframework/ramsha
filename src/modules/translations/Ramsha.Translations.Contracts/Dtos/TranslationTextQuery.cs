namespace Ramsha.Translations.Contracts;

/// <summary>
/// Editor comparison: fallback-enabled base culture versus the exact target culture/resource.
/// </summary>
public sealed record TranslationTextQuery(
    string ResourceName,
    string BaseCulture,
    string Culture,
    PaginationParams Pagination,
    string? Search = null,
    bool OnlyEmpty = false);

/// <summary>
/// Row returned when comparing a base culture value against a target culture translation.
/// </summary>
public sealed record TranslationTextDto(string Key, string? BaseValue, string? Value, bool HasOverride);
