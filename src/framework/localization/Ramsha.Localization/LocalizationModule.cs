using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Ramsha module that registers localization services, JSON resource loading, and default resources.
/// </summary>
public class LocalizationModule : RamshaModule
{
    /// <summary>
    /// Declares the dependency on <see cref="LocalizationAbstractionsModule"/>.
    /// </summary>
    /// <param name="context">The module registration context.</param>
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<LocalizationAbstractionsModule>();
    }

    /// <summary>
    /// Registers Ramsha localization services in the DI container.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddRamshaLocalizationServices();
    }
}
