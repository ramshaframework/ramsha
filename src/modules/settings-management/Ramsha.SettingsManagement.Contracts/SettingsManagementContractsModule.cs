using Ramsha.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

public class SettingsManagementContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
        .DependsOn<SettingsManagementSharedModule>().DependsOn<AuthorizationModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<SettingsManagementPermissionDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<SettingsManagementPermissionDefinitionProvider>());
    }
}
