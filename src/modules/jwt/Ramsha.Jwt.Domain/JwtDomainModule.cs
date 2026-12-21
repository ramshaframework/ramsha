using Ramsha.Common.Domain;

namespace Ramsha.Jwt.Domain;

/// <summary>
/// Domain module for JWT refresh token entities and management services.
/// </summary>
public class JwtDomainModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context.DependsOn<CommonDomainModule>();
    }
}
