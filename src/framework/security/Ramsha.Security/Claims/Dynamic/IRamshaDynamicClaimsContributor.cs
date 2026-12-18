using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>Trusted refresh of an already authenticated request principal. Does not issue tokens.
/// Contributors mutate only the supplied clone and must not trust claims as live membership data.</summary>
public interface IRamshaDynamicClaimsContributor
{
    int Order => 0;
    Task ContributeAsync(RamshaDynamicClaimsContext context, CancellationToken cancellationToken = default);
}

public sealed class RamshaDynamicClaimsContext(ClaimsPrincipal principal)
{
    public ClaimsPrincipal Principal { get; } = principal;
}

/// <summary>Scoped, idempotent refresh. Also usable by trusted non-HTTP callers before authorization.</summary>
public interface IRamshaDynamicClaimsTransformer
{
    Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default);
}
