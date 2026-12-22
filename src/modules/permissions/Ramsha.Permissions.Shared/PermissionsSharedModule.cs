using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization;

namespace Ramsha.Permissions.Shared;

/// <summary>
/// Shared module registering embedded localization resources for permissions.
/// </summary>
public class PermissionsSharedModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context) => context.DependsOn<LocalizationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaPermissions"))
            {
                options.Resources.Add<RamshaPermissionsResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaPermissionsResource>("Ramsha.Permissions.Shared.Resources.Permissions");
            }

            if (!options.Resources.ContainsKey("RamshaPermissionsUi"))
            {
                options.Resources.Add<RamshaPermissionsUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaPermissionsUiResource>("Ramsha.Permissions.Shared.Resources.PermissionsUi");
            }
        });
    }
}
