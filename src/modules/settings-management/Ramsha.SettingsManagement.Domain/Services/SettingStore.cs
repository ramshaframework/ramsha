using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

public class PersistSettingStore(ISettingManagerStore managerStore) : ISettingStore
{
    public Task<T?> GetValueAsync<T>(SettingDefinition def, string providerName, string providerKey)
        => managerStore.GetValueAsync<T>(def, providerName, providerKey);
    public Task<object?> GetValueAsync(SettingDefinition def, string providerName, string providerKey)
        => managerStore.GetValueAsync(def, providerName, providerKey);
    public async Task<SettingResolution<T>> TryGetValueAsync<T>(SettingDefinition def, string providerName, string providerKey)
    {
        SettingValues.CheckType<T>(def);
        var value = await managerStore.GetValueAsync(def, providerName, providerKey);
        if (value is null) return new(false, default);
        return new(true, value is T typed ? typed : await managerStore.GetValueAsync<T>(def, providerName, providerKey));
    }
}
