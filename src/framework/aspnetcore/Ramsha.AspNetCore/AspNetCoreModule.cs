using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;

namespace Ramsha.AspNetCore;

/// <summary>
/// Core Ramsha module for ASP.NET Core hosting, pipeline composition, exception handling,
/// dynamic claims, localization, cookies, and request-scoped units of work.
/// </summary>
public class AspNetCoreModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<CommonDomainModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddRamshaAspNetCoreService();
    }
}
