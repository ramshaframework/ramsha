using Ramsha.Localization;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

public class PermissionsContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<PermissionsSharedModule>().DependsOn<LocalizationModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaPermissions"))
                options.Resources.Add<RamshaPermissionsResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaPermissionsResource>("Ramsha.Permissions.Contracts.Resources.Permissions");
            if (!options.Resources.ContainsKey("RamshaPermissionsUi"))
                options.Resources.Add<RamshaPermissionsUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaPermissionsUiResource>("Ramsha.Permissions.Contracts.Resources.PermissionsUi");
        });
    }
}
