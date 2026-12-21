using Microsoft.Extensions.DependencyInjection;
using Ramsha.EntityFrameworkCore;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Persistence;

/// <summary>
/// Persistence module registering the settings management EF Core DbContext and repository.
/// </summary>
public class SettingsManagementPersistenceModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<SettingsManagementDomainModule>()
            .DependsOn<EntityFrameworkCoreModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddSettingsManagementPersistenceServices();
    }
}
