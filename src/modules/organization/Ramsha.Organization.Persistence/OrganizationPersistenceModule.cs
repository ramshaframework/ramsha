using Microsoft.Extensions.DependencyInjection;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.Domain;
namespace Ramsha.Organization.Persistence;
public class OrganizationPersistenceModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationDomainModule>().DependsOn<EntityFrameworkCoreModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddOrganizationDataIsolation();
        context.Services.AddRamshaDbContext<IOrganizationDbContext, OrganizationDbContext>(o => o.AddDefaultRepositories(includeAllEntities: true));
    }
}
