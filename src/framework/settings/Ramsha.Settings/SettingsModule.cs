

namespace Ramsha.Settings;

public class SettingsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<Ramsha.Localization.Abstractions.LocalizationAbstractionsModule>();
    }

    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddSettingsServices();
    }
}
