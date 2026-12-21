using Microsoft.Extensions.DependencyInjection;
using Ramsha.EntityFrameworkCore;
using Ramsha.Jwt.Domain;

namespace Ramsha.Jwt.Persistence;

/// <summary>
/// Persistence module registering EF Core storage for JWT refresh tokens.
/// </summary>
public class JwtPersistenceModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<JwtDomainModule>()
            .DependsOn<EntityFrameworkCoreModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddJwtPersistenceServices();
    }
}
