using Ramsha.Localization;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

public class SettingsManagementContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
        .DependsOn<SettingsManagementSharedModule>().DependsOn<LocalizationModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaSettingsManagement"))
                options.Resources.Add<RamshaSettingsManagementResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaSettingsManagementResource>("Ramsha.SettingsManagement.Contracts.Resources.SettingsManagement");
            if (!options.Resources.ContainsKey("RamshaSettingsManagementUi"))
                options.Resources.Add<RamshaSettingsManagementUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaSettingsManagementUiResource>("Ramsha.SettingsManagement.Contracts.Resources.SettingsManagementUi");
        });
    }
}
