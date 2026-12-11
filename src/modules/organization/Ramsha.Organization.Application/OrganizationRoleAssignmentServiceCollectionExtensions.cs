using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Application;

public static class OrganizationRoleAssignmentServiceCollectionExtensions
{
    public static IServiceCollection AddOrganizationRoleAssignmentServices(this IServiceCollection services)
    {
        services.Configure<OrganizationRoleAssignmentOptions>(o => o.Enabled = true);
        services.TryAddTransient<IOrganizationRoleAssignmentService, OrganizationRoleAssignmentService>();
        return services;
    }
}
