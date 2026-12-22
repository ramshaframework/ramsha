using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Domain module registering permission persistence contracts, managers, and policy guards.
/// </summary>
public class PermissionsDomainModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<PermissionsSharedModule>()
            .DependsOn<PermissionsContractsModule>()
            .DependsOn<CommonDomainModule>()
            .DependsOn<AuthorizationModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddPermissionsDomainServices();
    }
}
