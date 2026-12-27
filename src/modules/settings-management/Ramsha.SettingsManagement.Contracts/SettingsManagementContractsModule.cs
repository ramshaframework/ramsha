using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Contracts module registering settings management DTOs, service interfaces, and permission definitions.
/// </summary>
public class SettingsManagementContractsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<SettingsManagementSharedModule>()
            .DependsOn<AuthorizationModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.TryAddTransient<SettingsManagementPermissionDefinitionProvider>();
        context.Services.TryAddEnumerable(ServiceDescriptor.Transient<IPermissionDefinitionProvider, SettingsManagementPermissionDefinitionProvider>());
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<SettingsManagementPermissionDefinitionProvider>());
    }
}
