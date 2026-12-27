using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Permissions.Shared;
using Ramsha.Settings;

namespace Ramsha.Permissions.Contracts;

/// <summary>
/// Contracts module registering permission management options, permission definitions, and policy setting definitions.
/// </summary>
public class PermissionsContractsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<PermissionsSharedModule>().DependsOn<AuthorizationModule>().DependsOn<SettingsModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddOptions<PermissionPolicyOptions>();
        context.Services.AddTransient<PermissionsSettingDefinitionProvider>();
        context.Services.Configure<RamshaSettingsOptions>(o => o.DefinitionProviders.TryAdd<PermissionsSettingDefinitionProvider>());
        context.Services.TryAddTransient<PermissionManagementDefinitionProvider>();
        context.Services.TryAddEnumerable(ServiceDescriptor.Transient<IPermissionDefinitionProvider, PermissionManagementDefinitionProvider>());
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<PermissionManagementDefinitionProvider>());
    }
}
