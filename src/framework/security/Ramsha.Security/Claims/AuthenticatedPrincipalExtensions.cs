using System.Security.Claims;

namespace Ramsha.Security.Claims;

public static class AuthenticatedPrincipalExtensions
{
    /// <summary>Uses only authenticated identities and the configured user ID claim.
    /// Conflicting authenticated user IDs fail closed. Unauthenticated claims never
    /// supply or shadow the identity used to look up permissions.</summary>
    public static string? FindAuthenticatedUserId(this ClaimsPrincipal? principal)
    {
        var identifiers = principal?.Identities.Where(identity => identity.IsAuthenticated)
            .SelectMany(identity => identity.FindAll(RamshaClaimsTypes.UserId))
            .Select(claim => claim.Value).Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return identifiers is { Length: 1 } ? identifiers[0] : null;
    }
}
