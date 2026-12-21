using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Application;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Application;

/// <summary>
/// Application module registering settings management services and authorization core services.
/// </summary>
public class SettingsManagementApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<SettingsManagementContractsModule>()
            .DependsOn<SettingsManagementDomainModule>()
            .DependsOn<CommonApplicationModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddSettingsManagementApplicationServices();
        context.Services.AddAuthorizationCore();
    }
}
