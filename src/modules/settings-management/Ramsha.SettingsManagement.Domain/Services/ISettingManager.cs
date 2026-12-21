using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Trusted domain manager contract for reading, writing, and deleting persisted setting overrides.
/// </summary>
public interface ISettingManager
{
    /// <summary>Gets the typed value for a setting, falling back to its definition default.</summary>
    Task<T?> GetValueAsync<T>(string settingName, string providerName, string? providerKey);

    /// <summary>Gets the untyped value for a setting, falling back to its definition default.</summary>
    Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey);

    /// <summary>Gets all setting values for the specified provider scope.</summary>
    Task<List<SettingValue>> GetAllAsync(string providerName, string? providerKey);

    /// <summary>Sets a typed setting value in the specified provider scope.</summary>
    Task SetAsync<T>(string settingName, T? settingValue, string providerName, string? providerKey, bool replaceExist = true);

    /// <summary>Sets or resets a JSON-serialized setting value in the specified provider scope.</summary>
    Task SetAsync(string settingName, string? jsonSettingValue, string providerName, string? providerKey, bool replaceExist = true);

    /// <summary>Deletes a setting override for the specified provider scope.</summary>
    Task DeleteAsync(string settingName, string providerName, string? providerKey);
}
