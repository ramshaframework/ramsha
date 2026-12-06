using Ramsha.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Contracts;

namespace Ramsha.SettingsManagement.Api;

public class SettingsManagementApiModule : RamshaModule
{
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        // Temporary: use the API's existing ASP.NET Core dependency while NuGet is
        // blocked. Move this registration with the adapter to infrastructure later.
        context.Services.AddDataProtection();
        context.Services.TryAddSingleton<ISettingValueProtector, SettingValueProtector>();
    }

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
