using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Domain;
public class OrganizationDomainModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<CommonDomainModule>().DependsOn<OrganizationContractsModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.TryAddScoped<IOrganizationRoleAssignmentReader, OrganizationRoleAssignmentReader>();
        context.Services.Replace(ServiceDescriptor.Transient<IOrganizationScopeAccessValidator, OrganizationScopeAccessValidator>());
        context.Services.Replace(ServiceDescriptor.Transient<IGlobalOrganizationAccessSeeder, GlobalOrganizationAccessSeeder>());
    }
}
