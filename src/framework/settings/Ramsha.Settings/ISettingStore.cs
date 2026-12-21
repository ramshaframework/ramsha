namespace Ramsha.Settings;

/// <summary>
/// Persisted value store queried for a specific provider scope and key.
/// </summary>
public interface ISettingStore
{
    /// <summary>
    /// Attempts to read a typed value while distinguishing a missing entry from a default value.
    /// </summary>
    /// <typeparam name="T">The expected value type.</typeparam>
    /// <param name="def">The setting definition.</param>
    /// <param name="providerName">The provider scope name.</param>
    /// <param name="providerKey">The provider scope key.</param>
    async Task<SettingResolution<T>> TryGetValueAsync<T>(SettingDefinition def, string providerName, string providerKey)
    {
        var raw = await GetValueAsync(def, providerName, providerKey);
        if (raw is null)
        {
            return new(false, default);
        }

        return new(true, await GetValueAsync<T>(def, providerName, providerKey));
    }

    /// <summary>
    /// Reads the stored setting value converted to <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The expected value type.</typeparam>
    /// <param name="def">The setting definition.</param>
    /// <param name="providerName">The provider scope name.</param>
    /// <param name="providerKey">The provider scope key.</param>
    Task<T?> GetValueAsync<T>(SettingDefinition def, string providerName, string providerKey);

    /// <summary>
    /// Reads the stored setting value as an untyped object.
    /// </summary>
    /// <param name="def">The setting definition.</param>
    /// <param name="providerName">The provider scope name.</param>
    /// <param name="providerKey">The provider scope key.</param>
    Task<object?> GetValueAsync(SettingDefinition def, string providerName, string providerKey);
}
