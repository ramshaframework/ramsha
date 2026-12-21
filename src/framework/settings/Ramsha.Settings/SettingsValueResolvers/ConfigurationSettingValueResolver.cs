using Microsoft.Extensions.Configuration;

namespace Ramsha.Settings;

/// <summary>
/// Setting value resolver backed by <see cref="IConfiguration"/> (provider name <c>C</c>).
/// </summary>
/// <param name="configuration">The application configuration root.</param>
public class ConfigurationSettingValueResolver(IConfiguration configuration) : SettingValueResolver("C")
{
    /// <inheritdoc />
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;

    /// <inheritdoc />
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
    {
        SettingValues.CheckType<T>(def);
        var section = def.GroupName is not null
            ? configuration.GetSection(def.GroupName).GetSection(def.Name)
            : configuration.GetSection(def.Name);

        // Group names organize the editor; fully qualified setting names can
        // also be used directly in configuration. Keep legacy grouped priority.
        if (!section.Exists() && def.GroupName is not null)
        {
            section = configuration.GetSection(def.Name);
        }

        if (!section.Exists())
        {
            return Task.FromResult(new SettingResolution<T>(false, default));
        }

        return Task.FromResult(new SettingResolution<T>(true, (T?)section.Get(def.ValueType)));
    }
}
