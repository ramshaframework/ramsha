using Ramsha.AspNetCore.Mvc;
using Ramsha.Organization.Shared;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Organization.Application;
using Ramsha.Organization.AspNetCore;
namespace Ramsha.Organization.Api;
public class OrganizationApiModule : RamshaModule
{
    public override void BuildServices(BuildServicesContext context)
    {
        // Static permission evaluation runs before MVC binds the authoritative body/path.
        // Keep named policies and explicit host overrides, but default delegated gates
        // defer resource authorization to the mandatory checks inside each service.
        context.Services.AddAuthorizationCore(options =>
        {
            foreach (var permission in OrganizationPermissions.Delegatable)
                if (options.GetPolicy(permission) is null)
                    options.AddPolicy(permission, policy => policy.RequireAuthenticatedUser());
        });
    }

    public override void Prepare(PrepareContext context)
        => context.PrepareOptions<IMvcBuilder>(mvc => mvc.AddApplicationPart(typeof(CompaniesController).Assembly));
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationApplicationModule>()
        .DependsOn<OrganizationAspNetCoreModule>().DependsOn<AspNetCoreMvcModule>();
}
