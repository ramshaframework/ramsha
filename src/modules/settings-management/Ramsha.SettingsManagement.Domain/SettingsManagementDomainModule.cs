using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Domain module registering setting management services, resolvers, and persistence stores.
/// </summary>
public class SettingsManagementDomainModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<SettingsManagementSharedModule>()
            .DependsOn<CommonDomainModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddSettingsManagementDomainServices();
    }
}
