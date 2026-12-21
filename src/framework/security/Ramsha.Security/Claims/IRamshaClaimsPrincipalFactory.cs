using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Builds or enriches a <see cref="ClaimsPrincipal"/> by running registered transformers.
/// </summary>
public interface IRamshaClaimsPrincipalFactory
{
    /// <summary>
    /// Creates a new principal or transforms <paramref name="existsClaimsPrincipal"/> using registered transformers.
    /// </summary>
    /// <param name="existsClaimsPrincipal">An optional existing principal to enrich.</param>
    Task<ClaimsPrincipal> CreateAsync(ClaimsPrincipal? existsClaimsPrincipal = null);
}
