using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization;

namespace Ramsha.Identity.Shared;

/// <summary>
/// Shared module registering embedded localization resources for identity.
/// </summary>
public class IdentitySharedModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context) => context.DependsOn<LocalizationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaIdentity"))
            {
                options.Resources.Add<RamshaIdentityResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaIdentityResource>("Ramsha.Identity.Shared.Resources.Identity");
            }

            if (!options.Resources.ContainsKey("RamshaIdentityUi"))
            {
                options.Resources.Add<RamshaIdentityUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaIdentityUiResource>("Ramsha.Identity.Shared.Resources.IdentityUi");
            }
        });
    }
}
