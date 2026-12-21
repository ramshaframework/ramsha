using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.SettingsManagement.Contracts;

namespace Ramsha.SettingsManagement.Api;

/// <summary>
/// API module registering the settings management HTTP controller part.
/// </summary>
public class SettingsManagementApiModule : RamshaModule
{
    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<IMvcBuilder>(builder => builder.AddApplicationPart(typeof(SettingsController).Assembly));
    }

    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
            .DependsOn<SettingsManagementContractsModule>()
            .DependsOn<AspNetCoreMvcModule>();
    }
}
