using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Organization.Application;
using Ramsha.Organization.AspNetCore;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Api;

/// <summary>
/// API module registering organization HTTP controllers and delegatable authorization gates.
/// </summary>
public class OrganizationApiModule : RamshaModule
{
    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        // Static permission evaluation runs before MVC binds the authoritative body/path.
        // Keep named policies and explicit host overrides, but default delegated gates
        // defer resource authorization to the mandatory checks inside each service.
        context.Services.AddAuthorizationCore(options =>
        {
            foreach (var permission in OrganizationPermissions.Delegatable)
            {
                if (options.GetPolicy(permission) is null)
                {
                    options.AddPolicy(permission, policy => policy.RequireAuthenticatedUser());
                }
            }
        });
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
        => context.PrepareOptions<IMvcBuilder>(mvc => mvc.AddApplicationPart(typeof(CompaniesController).Assembly));

    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationApplicationModule>()
            .DependsOn<OrganizationAspNetCoreModule>()
            .DependsOn<AspNetCoreMvcModule>();
}
