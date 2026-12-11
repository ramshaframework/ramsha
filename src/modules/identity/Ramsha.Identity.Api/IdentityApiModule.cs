using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Api;

public class IdentityApiModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
                .DependsOn<AspNetCoreMvcModule>()
        .DependsOn<IdentityContractsModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddAuthorization(options =>
        {
            // No assumed admin role and no authenticated-user-only administrative access.
            // Honor host configuration whether it is registered before or after this module.
            if (options.GetPolicy(IdentityApiPolicies.Management) is null)
                options.AddPolicy(IdentityApiPolicies.Management, policy =>
                    policy.RequireAuthenticatedUser().RequireAssertion(_ => false));
        });
    }

    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<IMvcBuilder>(builder =>
        {
            builder.AddIdentityGenericControllers();
        });
    }
}
