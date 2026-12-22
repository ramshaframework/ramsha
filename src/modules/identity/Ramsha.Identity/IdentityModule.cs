using Ramsha.Identity.Api;
using Ramsha.Identity.Application;
using Ramsha.Identity.Persistence;

namespace Ramsha.Identity;

/// <summary>
/// Composite module bundling identity application, persistence, and API layers.
/// </summary>
public class IdentityModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
            .DependsOn<IdentityApplicationModule>()
            .DependsOn<IdentityPersistenceModule>()
            .DependsOn<IdentityApiModule>();
    }
}
