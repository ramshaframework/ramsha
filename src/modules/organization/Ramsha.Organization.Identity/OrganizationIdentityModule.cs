using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;

namespace Ramsha.Organization.Identity;

/// <summary>Optional built-in Identity role-deletion cleanup. Enable Identity normally.
/// Role-access management itself is owned by OrganizationRolesModule and uses neutral finders.</summary>
public class OrganizationIdentityModule : RamshaModule
{
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationRolesModule>().DependsOn<IdentityDomainModule>();

    public override void BuildServices(BuildServicesContext context)
    {
        var types = context.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        if (types.GetIdentityIdOrBase() != typeof(Guid))
            throw new RamshaException("OrganizationIdentityModule requires Guid Identity keys. OrganizationModule itself has no Identity dependency.");
        context.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IIdentityRoleDeletionHandler<Guid>, OrganizationRoleDeletionHandler>());
    }
}
