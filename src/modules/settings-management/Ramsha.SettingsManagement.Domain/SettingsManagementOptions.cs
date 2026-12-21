namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Configuration options listing registered <see cref="ISettingManagerResolver"/> types.
/// </summary>
public class SettingsManagementOptions
{
    /// <summary>Gets the ordered list of setting manager resolver types.</summary>
    public ITypeList<ISettingManagerResolver> ManagerResolvers { get; }

    /// <summary>Initializes a new <see cref="SettingsManagementOptions"/> instance.</summary>
    public SettingsManagementOptions()
    {
        ManagerResolvers = new TypeList<ISettingManagerResolver>();
    }
}
