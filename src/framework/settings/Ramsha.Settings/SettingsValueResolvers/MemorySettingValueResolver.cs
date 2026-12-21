namespace Ramsha.Settings;

/// <summary>
/// Fallback setting value resolver returning each definition's <see cref="SettingDefinition.DefaultValue"/>
/// (provider name <c>M</c>).
/// </summary>
public class MemorySettingValueResolver() : SettingValueResolver("M")
{
    /// <inheritdoc />
    public override Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => Task.FromResult((T?)def.DefaultValue);

    /// <inheritdoc />
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
    {
        SettingValues.CheckType<T>(def);
        return Task.FromResult(new SettingResolution<T>(true, (T?)def.DefaultValue));
    }
}
