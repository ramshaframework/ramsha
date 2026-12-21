using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Reads and writes setting overrides for a specific management provider scope.
/// </summary>
public interface ISettingManagerResolver
{
    /// <summary>Whether this exact provider scope has a value, without definition fallback.</summary>
    async Task<bool> HasValueAsync(SettingDefinition setting, string providerKey)
        => await GetValueAsync(setting, providerKey) is not null;

    /// <summary>Gets the provider scope name.</summary>
    string GetProviderName();

    /// <summary>Normalizes the provider key for this scope.</summary>
    string NormalizeProviderKey(string? providerKey) => providerKey ?? string.Empty;

    /// <summary>Sets a JSON-serialized setting value, optionally preserving an existing override.</summary>
    async Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey, bool replaceExist)
    {
        if (!replaceExist && await GetValueAsync(setting, providerKey) is not null)
        {
            return;
        }

        await SetAsync(setting, jsonSettingValue, providerKey);
    }

    /// <summary>Gets the typed setting value for the exact scope.</summary>
    Task<T?> GetValueAsync<T>(SettingDefinition setting, string providerKey);

    /// <summary>Gets the untyped setting value for the exact scope.</summary>
    Task<object?> GetValueAsync(SettingDefinition setting, string providerKey);

    /// <summary>Sets a typed setting value for the exact scope.</summary>
    Task SetAsync<T>(SettingDefinition setting, T? settingValue, string providerKey);

    /// <summary>Sets a JSON-serialized setting value for the exact scope.</summary>
    Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey);
}
