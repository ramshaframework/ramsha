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
        context.Services.Configure<RamshaLocalizationOptions>(o =>
        {
            if (!o.Resources.ContainsKey("Organization")) o.Resources.Add<OrganizationResource>()
                .SetEmbeddedJson<OrganizationResource>("Ramsha.Organization.Contracts.Resources.Organization").ExposeToClient();
        });
    }
}
