using Ramsha.AspNetCore.Mvc;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Api;

/// <summary>
/// API module registering HTTP controllers for permission management and auditing.
/// </summary>
public class PermissionsApiModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<PermissionsContractsModule>()
            .DependsOn<AspNetCoreMvcModule>();
    }
}
