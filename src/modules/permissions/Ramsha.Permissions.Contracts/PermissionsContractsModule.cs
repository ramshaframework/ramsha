using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

public class PermissionsContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<PermissionsSharedModule>().DependsOn<AuthorizationModule>();
    }
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<PermissionManagementDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<PermissionManagementDefinitionProvider>());
    }
}
