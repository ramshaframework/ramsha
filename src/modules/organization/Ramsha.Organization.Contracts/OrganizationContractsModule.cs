using Ramsha.Organization.Shared;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
namespace Ramsha.Organization.Contracts;
public class OrganizationContractsModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationSharedModule>().DependsOn<AuthorizationModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<OrganizationPermissionDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<OrganizationPermissionDefinitionProvider>());

    }
}
