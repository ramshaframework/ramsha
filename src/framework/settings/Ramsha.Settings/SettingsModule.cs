using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

/// <summary>
/// Ramsha module that registers the settings definition catalog, value resolvers, and option validation services.
/// </summary>
public class SettingsModule : RamshaModule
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
    /// Registers Ramsha settings services in the DI container.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddSettingsServices();
    }
}
