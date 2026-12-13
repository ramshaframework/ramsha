using Ramsha.Settings;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

public class PermissionsContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<PermissionsSharedModule>().DependsOn<AuthorizationModule>().DependsOn<SettingsModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddOptions<PermissionPolicyOptions>();
        context.Services.AddTransient<PermissionsSettingDefinitionProvider>();
        context.Services.Configure<RamshaSettingsOptions>(o => o.DefinitionProviders.TryAdd<PermissionsSettingDefinitionProvider>());
        context.Services.AddTransient<PermissionManagementDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<PermissionManagementDefinitionProvider>());
    }
}
