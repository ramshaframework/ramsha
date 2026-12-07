namespace Ramsha.Translations.Contracts;

/// <summary>Editor comparison: fallback-enabled base culture versus the exact target culture/resource.</summary>
public sealed record TranslationTextQuery(
    string ResourceName, string BaseCulture, string Culture,
    PaginationParams Pagination, string? Search = null, bool OnlyEmpty = false);

public sealed record TranslationTextDto(string Key, string? BaseValue, string? Value, bool HasOverride);
