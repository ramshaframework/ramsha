using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.Domain;

namespace Ramsha.Organization.Persistence;

/// <summary>
/// Persistence module registering the organization DbContext, data isolation, and query readers.
/// </summary>
public class OrganizationPersistenceModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationDomainModule>().DependsOn<EntityFrameworkCoreModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddOrganizationDataIsolation();
        context.Services.TryAddTransient<IOrganizationRoleAssignmentQueryReader, OrganizationRoleAssignmentQueryReader>();
        context.Services.TryAddTransient<ICompanyMembershipReader, CompanyMembershipReader>();
        // Bind built-in repositories to the replaceable contract, not the concrete
        // default context. AppOrganizationDbContext can then own this entire model.
        context.Services.AddRamshaDbContext<IOrganizationDbContext, OrganizationDbContext>(
            o => o.AddDefaultRepositories<IOrganizationDbContext>(includeAllEntities: true));
    }
}
