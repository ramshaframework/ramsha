namespace Ramsha.Settings;

public interface ISettingValueResolver
{
    // Existing custom resolvers remain compatible. Override this method when a
    // value-type provider needs to distinguish missing from default(T).
    async Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def)
    {
        var value = await ResolveAsync<T>(def);
        return new(value is not null, value);
    }

    string GetProviderName();
    Task<T?> ResolveAsync<T>(SettingDefinition def);
}
