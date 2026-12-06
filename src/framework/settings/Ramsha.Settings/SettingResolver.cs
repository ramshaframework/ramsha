namespace Ramsha.Settings;

public class SettingResolver(ISettingDefinitionStore definitionStore,
    ISettingValueResolverManager settingValueResolver) : ISettingResolver
{
    public async Task<T?> ResolveAsync<T>(string name)
    {
        var setting = await definitionStore.FindAsync(name);
        if (setting is null) return default;
        SettingValues.CheckType<T>(setting);
        foreach (var resolver in settingValueResolver.Resolvers)
        {
            if (setting.Providers.Count > 0 && !setting.Providers.Contains(resolver.GetProviderName())) continue;
            var result = await resolver.TryResolveAsync<T>(setting);
            if (result.Found) return result.Value;
        }
        return default;
    }
}
