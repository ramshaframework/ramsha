using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.AspNetCore;

namespace Ramsha.Account.Auth.ApiAuth;

/// <summary>
/// Module registering cookie-based API authentication endpoints.
/// </summary>
public class AccountApiAuthModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
            .DependsOn<IdentityAspNetCoreModule>()
            .DependsOn<AspNetCoreMvcModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<IMvcBuilder>(builder =>
        {
            builder.AddAccountApiAuthGenericControllers();
        });
    }
}
