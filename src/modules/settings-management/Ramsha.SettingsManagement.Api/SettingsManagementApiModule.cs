using Ramsha.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.SettingsManagement.Contracts;

namespace Ramsha.SettingsManagement.Api;

public class SettingsManagementApiModule : RamshaModule
{
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<IMvcBuilder>(builder => builder.AddApplicationPart(typeof(SettingsController).Assembly));
    }

    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
        .DependsOn<SettingsManagementContractsModule>()
        .DependsOn<AspNetCoreMvcModule>();
    }
}
