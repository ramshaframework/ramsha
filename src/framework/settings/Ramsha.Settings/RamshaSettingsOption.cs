namespace Ramsha.Settings;

/// <summary>
/// Configuration options registering setting definition providers and ordered value resolvers.
/// </summary>
public class RamshaSettingsOptions
{
    /// <summary>
    /// Gets the list of <see cref="ISettingDefinitionProvider"/> types executed when building the catalog.
    /// </summary>
    public ITypeList<ISettingDefinitionProvider> DefinitionProviders { get; }

    /// <summary>
    /// Gets the ordered list of <see cref="ISettingValueResolver"/> types queried during setting resolution.
    /// </summary>
    public ITypeList<ISettingValueResolver> ValueResolvers { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaSettingsOptions"/>.
    /// </summary>
    public RamshaSettingsOptions()
    {
        DefinitionProviders = new TypeList<ISettingDefinitionProvider>();
        ValueResolvers = new TypeList<ISettingValueResolver>();
    }
}
