using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.AspNetCore;

/// <summary>
/// ASP.NET Core infrastructure adapters for Settings Management, independent of MVC and persistence.
/// </summary>
public class SettingsManagementAspNetCoreModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<SettingsManagementDomainModule>()
            .DependsOn<AspNetCoreModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddSettingsManagementAspNetCoreServices();
    }
}
