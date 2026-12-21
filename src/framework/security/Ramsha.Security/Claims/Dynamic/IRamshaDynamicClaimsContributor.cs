using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Trusted refresh of an already authenticated request principal. Does not issue tokens.
/// Contributors mutate only the supplied clone and must not trust claims as live membership data.
/// </summary>
public interface IRamshaDynamicClaimsContributor
{
    /// <summary>
    /// Gets the execution order for this contributor (lower values run first).
    /// </summary>
    int Order => 0;

    /// <summary>
    /// Updates the cloned principal inside <paramref name="context"/> with fresh dynamic claims.
    /// </summary>
    /// <param name="context">The dynamic claims context wrapping the cloned principal.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task ContributeAsync(RamshaDynamicClaimsContext context, CancellationToken cancellationToken = default);
}

/// <summary>
/// Context passed to <see cref="IRamshaDynamicClaimsContributor.ContributeAsync"/>.
/// </summary>
/// <param name="principal">The cloned principal safe to mutate.</param>
public sealed class RamshaDynamicClaimsContext(ClaimsPrincipal principal)
{
    /// <summary>
    /// Gets the cloned <see cref="ClaimsPrincipal"/> being refreshed.
    /// </summary>
    public ClaimsPrincipal Principal { get; } = principal;
}

/// <summary>
/// Scoped, idempotent refresh. Also usable by trusted non-HTTP callers before authorization.
/// </summary>
public interface IRamshaDynamicClaimsTransformer
{
    /// <summary>
    /// Refreshes the supplied authenticated principal and returns the transformed clone.
    /// </summary>
    /// <param name="principal">The principal to refresh.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default);
}
