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
        context.Services.TryAddTransient<OrganizationScopeManagementAuthorizer>();
        context.Services.TryAddTransient<IOrganizationScopeManagementAuthorizer>(sp =>
            sp.GetRequiredService<OrganizationScopeManagementAuthorizer>());
        // Replace only the framework fallback, not an application-provided reader.
        foreach (var fallback in context.Services.Where(d => d.ServiceType == typeof(IScopedRoleAssignmentReader)
            && d.ImplementationType == typeof(DefaultScopedRoleAssignmentReader)).ToArray())
            context.Services.Remove(fallback);
        context.Services.TryAddScoped<IScopedRoleAssignmentReader, OrganizationRoleAssignmentReader>();
        context.Services.Replace(ServiceDescriptor.Transient<IOrganizationScopeAccessValidator, OrganizationScopeAccessValidator>());
        context.Services.Replace(ServiceDescriptor.Transient<IGlobalOrganizationAccessSeeder, GlobalOrganizationAccessSeeder>());
    }
}
