using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Application module registering permission management, auditing, effective evaluation, and caching services.
/// </summary>
public class PermissionsApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<PermissionsContractsModule>()
            .DependsOn<PermissionsDomainModule>()
            .DependsOn<CommonApplicationModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddPermissionsApplicationServices();
    }
}
