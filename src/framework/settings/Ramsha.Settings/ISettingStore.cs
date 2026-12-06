namespace Ramsha.Settings;

public interface ISettingStore
{
    async Task<SettingResolution<T>> TryGetValueAsync<T>(SettingDefinition def, string providerName, string providerKey)
    {
        var raw = await GetValueAsync(def, providerName, providerKey);
        if (raw is null) return new(false, default);
        return new(true, await GetValueAsync<T>(def, providerName, providerKey));
    }

    Task<T?> GetValueAsync<T>(SettingDefinition def, string providerName, string providerKey);
    Task<object?> GetValueAsync(SettingDefinition def, string providerName, string providerKey);
}
