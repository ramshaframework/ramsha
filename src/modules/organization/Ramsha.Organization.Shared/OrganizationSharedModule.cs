using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization;

namespace Ramsha.Organization.Shared;

public class OrganizationSharedModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<LocalizationModule>();

    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaOrganization"))
                options.Resources.Add<RamshaOrganizationResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaOrganizationResource>("Ramsha.Organization.Shared.Resources.Organization");
            if (!options.Resources.ContainsKey("RamshaOrganizationUi"))
                options.Resources.Add<RamshaOrganizationUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaOrganizationUiResource>("Ramsha.Organization.Shared.Resources.OrganizationUi");
        });
    }
}
