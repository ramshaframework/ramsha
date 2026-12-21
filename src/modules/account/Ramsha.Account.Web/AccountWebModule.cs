using Ramsha.Identity.AspNetCore;

namespace Ramsha.Account.Web;

/// <summary>
/// Web module enabling account UI features on top of Identity ASP.NET Core integration.
/// </summary>
public class AccountWebModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context.DependsOn<IdentityAspNetCoreModule>();
    }
}
