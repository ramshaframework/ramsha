using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Security-hardened extensions for reading identity claims from authenticated identities only.
/// </summary>
public static class AuthenticatedPrincipalExtensions
{
    /// <summary>
    /// Uses only authenticated identities and the configured user ID claim.
    /// Conflicting authenticated user IDs fail closed. Unauthenticated claims never
    /// supply or shadow the identity used to look up permissions.
    /// </summary>
    /// <param name="principal">The claims principal to inspect.</param>
    /// <returns>The single unambiguous authenticated user ID, or <see langword="null"/>.</returns>
    public static string? FindAuthenticatedUserId(this ClaimsPrincipal? principal)
    {
        var identifiers = principal?.Identities
            .Where(identity => identity.IsAuthenticated)
            .SelectMany(identity => identity.FindAll(RamshaClaimsTypes.UserId))
            .Select(claim => claim.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .ToArray();

        return identifiers is { Length: 1 } ? identifiers[0] : null;
    }
}
