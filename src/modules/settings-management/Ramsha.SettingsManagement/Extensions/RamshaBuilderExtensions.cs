using Ramsha.SettingsManagement;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling the settings management module.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="SettingsManagementModule"/>.</summary>
    public static RamshaBuilder AddSettingsManagement(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<SettingsManagementModule>();
        return ramsha;
    }
}
