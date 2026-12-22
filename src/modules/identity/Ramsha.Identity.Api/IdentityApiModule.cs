using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Contracts;

namespace Ramsha.Identity.Api;

/// <summary>
/// API module registering generic user and role management controllers.
/// </summary>
public class IdentityApiModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<AspNetCoreMvcModule>()
            .DependsOn<IdentityContractsModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<IMvcBuilder>(builder =>
        {
            builder.AddIdentityGenericControllers();
        });
    }
}
