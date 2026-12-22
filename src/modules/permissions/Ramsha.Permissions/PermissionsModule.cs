using Ramsha.Permissions.Api;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Persistence;

namespace Ramsha.Permissions;

/// <summary>
/// Composite module bundling permissions application, persistence, and API layers.
/// </summary>
public class PermissionsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
            .DependsOn<PermissionsApplicationModule>()
            .DependsOn<PermissionsPersistenceModule>()
            .DependsOn<PermissionsApiModule>();
    }
}
