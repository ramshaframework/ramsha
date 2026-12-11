
using Ramsha.Identity.Shared;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Settings;

namespace Ramsha.Identity.Contracts;

public class IdentityContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
        .DependsOn<IdentitySharedModule>()
        .DependsOn<SettingsModule>();
    }
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<RamshaTypeReplacementOptions>(options => { });
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<IdentitySettingDefinitionProvider>();
        context.Services.Configure<RamshaSettingsOptions>(options =>
            options.DefinitionProviders.TryAdd<IdentitySettingDefinitionProvider>());
    }

}
