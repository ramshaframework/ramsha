using Microsoft.Extensions.DependencyInjection;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Ramsha module that registers LiteBus-backed mediator, local event bus, and unit-of-work event bus implementations.
/// </summary>
public class LocalMessagingModule : RamshaModule
{
    /// <summary>
    /// Declares the dependency on <see cref="LocalMessagingAbstractionsModule"/>.
    /// </summary>
    /// <param name="context">The module registration context.</param>
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<LocalMessagingAbstractionsModule>();
    }

    /// <summary>
    /// Registers <see cref="IRamshaMediator"/>, <see cref="ILocalBus"/>, <see cref="IUnitOfWorkLocalEventBus"/>,
    /// and configured LiteBus handlers.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddScoped<IRamshaMediator, RamshaMediator>();
        context.Services.AddScoped<ILocalBus, LocalBus>();
        context.Services.AddScoped<IUnitOfWorkLocalEventBus, UnitOfWorkLocalBus>();

        var options = context.Services.ExecutePreparedOptions<LocalMessagingOptions>();

        context.Services.RegisterLocalMessagingOptions(options);
    }
}
