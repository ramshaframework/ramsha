using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.AspNetCore;

namespace Ramsha.Account.Auth.WebAuth;

/// <summary>
/// Web authentication module registering MVC cookie-based login controllers.
/// </summary>
public class AccountWebAuthModule : RamshaModule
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
            builder.AddWebAuthGenericControllers();
        });
    }
}
