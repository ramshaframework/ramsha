namespace Ramsha.Settings;

/// <summary>Optional optimization. Return only found names; a present key with null is a found value.
/// Definitions have already been filtered by this provider's allowlist.</summary>
public interface IBatchSettingValueResolver
{
    Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IReadOnlyList<SettingDefinition> definitions);
}

/// <summary>Optional exact-scope store reads. No defaults or cross-provider fallback.</summary>
public interface IBatchSettingStore
{
    Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(
        IReadOnlyList<SettingDefinition> definitions, string providerName, string providerKey);
}
