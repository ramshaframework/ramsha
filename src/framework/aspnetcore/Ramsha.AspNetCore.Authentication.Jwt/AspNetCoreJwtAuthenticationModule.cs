using Ramsha.Security;

namespace Ramsha.AspNetCore.Authentication.Jwt;

/// <summary>
/// Ramsha module providing JWT bearer authentication integration for ASP.NET Core.
/// </summary>
public class AspNetCoreJwtAuthenticationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<SecurityModule>();
    }
}
