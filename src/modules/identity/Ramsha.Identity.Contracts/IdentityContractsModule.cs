using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Identity.Shared;
using Ramsha.Settings;

namespace Ramsha.Identity.Contracts;

/// <summary>
/// Contracts module registering identity DTOs, permission definitions, and policy setting definitions.
/// </summary>
public class IdentityContractsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<IdentitySharedModule>()
            .DependsOn<AuthorizationModule>()
            .DependsOn<SettingsModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<RamshaTypeReplacementOptions>(options => { });
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.TryAddTransient<IdentityPermissionDefinitionProvider>();
        context.Services.TryAddEnumerable(ServiceDescriptor.Transient<IPermissionDefinitionProvider, IdentityPermissionDefinitionProvider>());
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<IdentityPermissionDefinitionProvider>());

        context.Services.AddTransient<IdentitySettingDefinitionProvider>();
        context.Services.Configure<RamshaSettingsOptions>(options =>
            options.DefinitionProviders.TryAdd<IdentitySettingDefinitionProvider>());
    }
}
