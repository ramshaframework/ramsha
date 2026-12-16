using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>Optional provenance capability. Custom resolvers must opt in to known
/// source keys; a requested target key alone does not prove where a value came from.</summary>
public interface ISettingManagerValueSource
{
    Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey);
}

public interface IBatchSettingManagerResolver
{
    Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(IReadOnlyList<SettingDefinition> definitions, string providerKey);
}

public abstract class SettingManagerResolver(string providerName, ISettingManagerStore store) : ISettingManagerResolver, IBatchSettingManagerResolver, ISettingManagerValueSource
{

    public virtual Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(null);

    public virtual string NormalizeProviderKey(string? providerKey) => GetNormalizedProviderKey(providerKey ?? string.Empty);

    public virtual Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey, bool replaceExist)
        => store.SetAsync(setting, jsonSettingValue, GetProviderName(), NormalizeProviderKey(providerKey), replaceExist);

    public virtual string GetProviderName() => providerName;

    // Management batches always redact secrets, unlike the trusted runtime batch store path.
    public virtual async Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(IReadOnlyList<SettingDefinition> definitions, string providerKey)
    {
        // A derived resolver may override individual reads. Do not bypass those semantics unless it explicitly overrides this batch method.
        if (GetType() == typeof(GlobalSettingManagerResolver) || GetType() == typeof(UserSettingManagerResolver))
            if (store is IBatchSettingManagerStore batch)
                return await batch.GetValuesAsync(definitions, GetProviderName(), NormalizeProviderKey(providerKey), includeSecretValues: false);
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            if (definition.IsEncrypted)
            {
                if (await HasValueAsync(definition, providerKey)) values.Add(definition.Name, null);
            }
            else
            {
                var value = await GetValueAsync(definition, providerKey);
                if (value is not null) values.Add(definition.Name, value);
            }
        }
        return values;
    }

    public virtual Task<bool> HasValueAsync(SettingDefinition setting, string providerKey)
        => store.HasValueAsync(setting, GetProviderName(), GetNormalizedProviderKey(providerKey));

    public virtual Task<T?> GetValueAsync<T>(SettingDefinition setting, string providerKey)
    {
        return store.GetValueAsync<T>(setting, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    public virtual Task<object?> GetValueAsync(SettingDefinition setting, string providerKey)
    {
        return store.GetValueAsync(setting, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    public virtual Task SetAsync<T>(SettingDefinition setting, T? settingValue, string providerKey)
    {
        return store.SetAsync(setting, settingValue, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    public virtual Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey)
    {
        return store.SetAsync(setting, jsonSettingValue, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    protected virtual string GetNormalizedProviderKey(string providerKey)
    {
        return providerKey;
    }
}
