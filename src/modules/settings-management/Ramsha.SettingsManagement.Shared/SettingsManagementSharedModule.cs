using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization;

namespace Ramsha.SettingsManagement.Shared;

/// <summary>
/// Shared module registering embedded localization resources for settings management.
/// </summary>
public class SettingsManagementSharedModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context) => context.DependsOn<LocalizationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaSettingsManagement"))
            {
                options.Resources.Add<RamshaSettingsManagementResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaSettingsManagementResource>("Ramsha.SettingsManagement.Shared.Resources.SettingsManagement");
            }

            if (!options.Resources.ContainsKey("RamshaSettingsManagementUi"))
            {
                options.Resources.Add<RamshaSettingsManagementUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaSettingsManagementUiResource>("Ramsha.SettingsManagement.Shared.Resources.SettingsManagementUi");
            }
        });
    }
}
