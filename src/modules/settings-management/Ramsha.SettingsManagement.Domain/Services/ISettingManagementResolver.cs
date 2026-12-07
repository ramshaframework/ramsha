using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

public interface ISettingManagerResolver
{
    /// <summary>Whether this exact provider scope has a value, without definition fallback.</summary>
    async Task<bool> HasValueAsync(SettingDefinition setting, string providerKey)
        => await GetValueAsync(setting, providerKey) is not null;

    string GetProviderName();
    string NormalizeProviderKey(string? providerKey) => providerKey ?? string.Empty;
    async Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey, bool replaceExist)
    {
        if (!replaceExist && await GetValueAsync(setting, providerKey) is not null) return;
        await SetAsync(setting, jsonSettingValue, providerKey);
    }
    Task<T?> GetValueAsync<T>(SettingDefinition setting, string providerKey);
    Task<object?> GetValueAsync(SettingDefinition setting, string providerKey);
    Task SetAsync<T>(SettingDefinition setting, T? settingValue, string providerKey);
    Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey);
}
