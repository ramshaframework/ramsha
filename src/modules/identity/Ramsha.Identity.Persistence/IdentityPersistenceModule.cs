using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Persistence.Extensions;

namespace Ramsha.Identity.Persistence;

/// <summary>
/// Persistence module registering EF Core storage and identity stores.
/// </summary>
public class IdentityPersistenceModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<IdentityDomainModule>()
            .DependsOn<EntityFrameworkCoreModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<RamshaIdentityOptions>(options =>
        {
            options.AddEntityFrameworkCore();
        });
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
    }
}
