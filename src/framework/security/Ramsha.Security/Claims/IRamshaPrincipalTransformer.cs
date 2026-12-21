namespace Ramsha.Security.Claims;

/// <summary>
/// Contributes or modifies claims on a <see cref="ClaimsPrincipal"/> created by <see cref="IRamshaClaimsPrincipalFactory"/>.
/// </summary>
public interface IRamshaClaimsPrincipalTransformer
{
    /// <summary>
    /// Transforms the principal stored in <paramref name="context"/>.
    /// </summary>
    /// <param name="context">The transformation context containing the principal and service provider.</param>
    Task TransformAsync(RamshaClaimsPrincipalContext context);
}
