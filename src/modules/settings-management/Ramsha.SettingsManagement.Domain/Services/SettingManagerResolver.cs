using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Optional provenance capability. Custom resolvers must opt in to known
/// source keys; a requested target key alone does not prove where a value came from.
/// </summary>
public interface ISettingManagerValueSource
{
    /// <summary>Returns the canonical source key attributed to a resolved value, or <see langword="null"/> if unknown.</summary>
    Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey);
}

/// <summary>
/// Optional batch read capability for management resolvers.
/// </summary>
public interface IBatchSettingManagerResolver
{
    /// <summary>Reads multiple setting overrides in one batch (redacting encrypted values).</summary>
    Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(IReadOnlyList<SettingDefinition> definitions, string providerKey);
}

/// <summary>
/// Base class for setting management resolvers backed by <see cref="ISettingManagerStore"/>.
/// </summary>
public abstract class SettingManagerResolver(string providerName, ISettingManagerStore store)
    : ISettingManagerResolver, IBatchSettingManagerResolver, ISettingManagerValueSource
{
    /// <inheritdoc />
    public virtual Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(null);

    /// <inheritdoc />
    public virtual string NormalizeProviderKey(string? providerKey) => GetNormalizedProviderKey(providerKey ?? string.Empty);

    /// <inheritdoc />
    public virtual Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey, bool replaceExist)
        => store.SetAsync(setting, jsonSettingValue, GetProviderName(), NormalizeProviderKey(providerKey), replaceExist);

    /// <inheritdoc />
    public virtual string GetProviderName() => providerName;

    /// <inheritdoc />
    // Management batches always redact secrets, unlike the trusted runtime batch store path.
    public virtual async Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(IReadOnlyList<SettingDefinition> definitions, string providerKey)
    {
        // A derived resolver may override individual reads. Do not bypass those semantics unless it explicitly overrides this batch method.
        if (GetType() == typeof(GlobalSettingManagerResolver) || GetType() == typeof(UserSettingManagerResolver))
        {
            if (store is IBatchSettingManagerStore batch)
            {
                return await batch.GetValuesAsync(definitions, GetProviderName(), NormalizeProviderKey(providerKey), includeSecretValues: false);
            }
        }

        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            if (definition.IsEncrypted)
            {
                if (await HasValueAsync(definition, providerKey))
                {
                    values.Add(definition.Name, null);
                }
            }
            else
            {
                var value = await GetValueAsync(definition, providerKey);
                if (value is not null)
                {
                    values.Add(definition.Name, value);
                }
            }
        }

        return values;
    }

    /// <inheritdoc />
    public virtual Task<bool> HasValueAsync(SettingDefinition setting, string providerKey)
        => store.HasValueAsync(setting, GetProviderName(), GetNormalizedProviderKey(providerKey));

    /// <inheritdoc />
    public virtual Task<T?> GetValueAsync<T>(SettingDefinition setting, string providerKey)
    {
        return store.GetValueAsync<T>(setting, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    /// <inheritdoc />
    public virtual Task<object?> GetValueAsync(SettingDefinition setting, string providerKey)
    {
        return store.GetValueAsync(setting, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    /// <inheritdoc />
    public virtual Task SetAsync<T>(SettingDefinition setting, T? settingValue, string providerKey)
    {
        return store.SetAsync(setting, settingValue, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    /// <inheritdoc />
    public virtual Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerKey)
    {
        return store.SetAsync(setting, jsonSettingValue, GetProviderName(), GetNormalizedProviderKey(providerKey));
    }

    /// <summary>Validates and normalizes the provider key for this resolver.</summary>
    protected virtual string GetNormalizedProviderKey(string providerKey)
    {
        return providerKey;
    }
}
