using Ramsha.SettingsManagement.Api;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.AspNetCore;
using Ramsha.SettingsManagement.Persistence;

namespace Ramsha.SettingsManagement;

/// <summary>
/// Aggregate module composing settings management ASP.NET Core, application, persistence, and API layers.
/// </summary>
public class SettingsManagementModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
            .DependsOn<SettingsManagementAspNetCoreModule>()
            .DependsOn<SettingsManagementApplicationModule>()
            .DependsOn<SettingsManagementPersistenceModule>()
            .DependsOn<SettingsManagementApiModule>();
    }
}
