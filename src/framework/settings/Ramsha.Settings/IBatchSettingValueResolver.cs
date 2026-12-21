namespace Ramsha.Settings;

/// <summary>
/// Optional optimization. Return only found names; a present key with <see langword="null"/> is a found value.
/// Definitions have already been filtered by this provider's allowlist.
/// </summary>
public interface IBatchSettingValueResolver
{
    /// <summary>
    /// Resolves multiple setting definitions in a single batch.
    /// </summary>
    /// <param name="definitions">The eligible setting definitions to resolve.</param>
    /// <returns>A dictionary containing only settings found by this provider.</returns>
    Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IReadOnlyList<SettingDefinition> definitions);
}

/// <summary>
/// Optional exact-scope store reads. No defaults or cross-provider fallback.
/// </summary>
public interface IBatchSettingStore
{
    /// <summary>
    /// Reads stored values for the specified definitions at the exact provider scope.
    /// </summary>
    /// <param name="definitions">The setting definitions to read.</param>
    /// <param name="providerName">The scope provider name.</param>
    /// <param name="providerKey">The scope provider key.</param>
    /// <returns>A dictionary containing only explicitly stored values at that scope.</returns>
    Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(
        IReadOnlyList<SettingDefinition> definitions,
        string providerName,
        string providerKey);
}
