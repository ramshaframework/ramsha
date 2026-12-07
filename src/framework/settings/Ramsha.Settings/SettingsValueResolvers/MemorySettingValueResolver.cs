namespace Ramsha.Settings;

public class MemorySettingValueResolver() : SettingValueResolver("M")
{
    public override Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => Task.FromResult((T?)def.DefaultValue);

    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
    {
        SettingValues.CheckType<T>(def);
        return Task.FromResult(new SettingResolution<T>(true, (T?)def.DefaultValue));
    }
}
