using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Localization;
namespace Ramsha.Organization.Contracts;
public class OrganizationContractsModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<AuthorizationModule>().DependsOn<LocalizationModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<OrganizationPermissionDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<OrganizationPermissionDefinitionProvider>());
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaOrganization"))
                options.Resources.Add<RamshaOrganizationResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaOrganizationResource>("Ramsha.Organization.Contracts.Resources.Organization");
            if (!options.Resources.ContainsKey("RamshaOrganizationUi"))
                options.Resources.Add<RamshaOrganizationUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaOrganizationUiResource>("Ramsha.Organization.Contracts.Resources.OrganizationUi");
        });
    }
}
