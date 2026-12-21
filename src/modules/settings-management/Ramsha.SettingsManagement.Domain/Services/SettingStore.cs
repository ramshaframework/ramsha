using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Runtime <see cref="ISettingStore"/> adapter delegating reads (including secrets) to <see cref="ISettingManagerStore"/>.
/// </summary>
public class PersistSettingStore(ISettingManagerStore managerStore) : ISettingStore, IBatchSettingStore
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(
        IReadOnlyList<SettingDefinition> definitions,
        string providerName,
        string providerKey)
    {
        if (managerStore is IBatchSettingManagerStore batch)
        {
            return await batch.GetValuesAsync(definitions, providerName, providerKey, includeSecretValues: true);
        }

        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            var value = await managerStore.GetValueAsync(definition, providerName, providerKey);
            if (value is not null)
            {
                values.Add(definition.Name, value);
            }
        }

        return values;
    }

    /// <inheritdoc />
    public Task<T?> GetValueAsync<T>(SettingDefinition def, string providerName, string providerKey)
        => managerStore.GetValueAsync<T>(def, providerName, providerKey);

    /// <inheritdoc />
    public Task<object?> GetValueAsync(SettingDefinition def, string providerName, string providerKey)
        => managerStore.GetValueAsync(def, providerName, providerKey);

    /// <inheritdoc />
    public async Task<SettingResolution<T>> TryGetValueAsync<T>(SettingDefinition def, string providerName, string providerKey)
    {
        SettingValues.CheckType<T>(def);
        var value = await managerStore.GetValueAsync(def, providerName, providerKey);
        if (value is null)
        {
            return new(false, default);
        }

        return new(true, value is T typed ? typed : await managerStore.GetValueAsync<T>(def, providerName, providerKey));
    }
}
