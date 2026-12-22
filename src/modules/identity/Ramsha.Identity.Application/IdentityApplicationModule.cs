using Ramsha.Common.Application;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.Application;

/// <summary>
/// Application module registering identity user and role services.
/// </summary>
public class IdentityApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<IdentityContractsModule>()
            .DependsOn<IdentityDomainModule>()
            .DependsOn<CommonApplicationModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddRamshaIdentityApplicationServices();
    }
}
