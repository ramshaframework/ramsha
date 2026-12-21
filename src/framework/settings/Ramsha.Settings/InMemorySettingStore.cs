namespace Ramsha.Settings;

/// <summary>
/// No-op <see cref="ISettingStore"/> implementation used when no persistent settings store is registered.
/// </summary>
public class NoneSettingStore : ISettingStore
{
    /// <inheritdoc />
    public Task<T?> GetValueAsync<T>(SettingDefinition def, string providerName, string providerKey)
    {
        return Task.FromResult<T?>(default);
    }

    /// <inheritdoc />
    public Task<object?> GetValueAsync(SettingDefinition def, string providerName, string providerKey)
    {
        return Task.FromResult<object?>(null);
    }
}
