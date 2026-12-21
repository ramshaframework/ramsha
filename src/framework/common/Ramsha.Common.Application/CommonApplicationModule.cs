using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.LocalMessaging;

namespace Ramsha.Common.Application;

/// <summary>
/// Ramsha module providing base application services and automatic registration of
/// <see cref="RamshaService"/> subclasses.
/// </summary>
public class CommonApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<CommonDomainModule>()
            .DependsOn<LocalMessagingModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddCommonApplicationServices();
    }
}
