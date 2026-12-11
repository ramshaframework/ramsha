using Ramsha.Identity.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Identity;

/// <summary>Explicit opt-in: scoped R memberships supplement global role keys.
/// Existing Identity UserRole rows and keys are never rewritten. Guid Identity keys required.</summary>
public class OrganizationIdentityModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationModule>().DependsOn<IdentityDomainModule>();
    public override void Prepare(PrepareContext context)
        => context.PrepareOptions<IMvcBuilder>(mvc => mvc.AddApplicationPart(typeof(OrganizationRoleAssignmentsController).Assembly));
    public override void BuildServices(BuildServicesContext context)
    {
        var types = context.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        if (types.GetIdentityIdOrBase() != typeof(Guid))
            throw new RamshaException("OrganizationIdentityModule requires Guid Identity keys. OrganizationModule itself has no Identity dependency.");
        context.Services.Replace(ServiceDescriptor.Scoped<IScopedRolePermissionKeyProvider, OrganizationRolePermissionKeyProvider>());
        context.Services.AddScoped<ScopedRolePermissionValueResolver>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.ValueResolvers.TryAdd<ScopedRolePermissionValueResolver>());
        context.Services.TryAddTransient<IOrganizationRoleAssignmentService, OrganizationRoleAssignmentService>();
        context.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IIdentityRoleDeletionHandler<Guid>, OrganizationRoleDeletionHandler>());
    }
}
