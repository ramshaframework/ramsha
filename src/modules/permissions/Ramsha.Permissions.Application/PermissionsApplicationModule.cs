using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Application;

namespace Ramsha.Permissions.Application;

public class PermissionsApplicationModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
        .DependsOn<PermissionsContractsModule>()
        .DependsOn<PermissionsDomainModule>()
        .DependsOn<CommonApplicationModule>();
    }

    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.TryAddTransient<IPermissionIdentityDirectory, DefaultPermissionIdentityDirectory>();
        context.Services.TryAddScoped<ScopedPermissionEvaluationCache>();
        context.Services.AddPermissionsApplicationServices();
    }
}
