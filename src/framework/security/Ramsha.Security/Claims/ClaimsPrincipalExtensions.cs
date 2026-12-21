using System.Security.Claims;
using Ramsha;
using Ramsha.Security.Claims;

namespace System.Security.Principal;

/// <summary>
/// Convenience extension methods for reading Ramsha-mapped claims from <see cref="ClaimsPrincipal"/>
/// and <see cref="ClaimsIdentity"/>.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Checks whether the principal carries a role claim matching <paramref name="roleName"/>.
    /// </summary>
    public static bool HasRole(this ClaimsPrincipal? principal, string roleName)
    {
        if (principal is null)
        {
            return false;
        }

        return principal.FindClaims(RamshaClaimsTypes.Role).Any(x => x.Value == roleName);
    }

    /// <summary>
    /// Checks whether the identity carries a role claim matching <paramref name="roleName"/>.
    /// </summary>
    public static bool HasRole(this ClaimsIdentity? identity, string roleName)
    {
        if (identity is null)
        {
            return false;
        }

        return identity.FindClaims(RamshaClaimsTypes.Role).Any(x => x.Value == roleName);
    }

    /// <summary>
    /// Returns distinct role claim values present on the principal.
    /// </summary>
    public static string[] GetRoles(this ClaimsPrincipal? principal)
    {
        return principal?.FindClaims(RamshaClaimsTypes.Role)
            .Select(x => x.Value)
            .Distinct()
            .ToArray() ?? [];
    }

    /// <summary>
    /// Returns distinct role claim values present on the identity.
    /// </summary>
    public static string[] GetRoles(this ClaimsIdentity? identity)
    {
        return identity?.FindClaims(RamshaClaimsTypes.Role)
            .Select(x => x.Value)
            .Distinct()
            .ToArray() ?? [];
    }

    /// <summary>
    /// Finds all claims of type <paramref name="claimType"/> on the principal.
    /// </summary>
    public static Claim[] FindClaims(this ClaimsPrincipal? principal, string claimType)
    {
        return [.. principal?.Claims.Where(x => x.Type == claimType) ?? []];
    }

    /// <summary>
    /// Finds all claims of type <paramref name="claimType"/> on the identity.
    /// </summary>
    public static Claim[] FindClaims(this ClaimsIdentity? identity, string claimType)
    {
        return [.. identity?.Claims.Where(x => x.Type == claimType) ?? []];
    }

    /// <summary>
    /// Returns the first email claim value on the principal, or <see langword="null"/>.
    /// </summary>
    public static string? FindEmail(this ClaimsPrincipal? principal)
    {
        return principal?.FindFirst(RamshaClaimsTypes.Email)?.Value;
    }

    /// <summary>
    /// Returns the first email claim value on the identity, or <see langword="null"/>.
    /// </summary>
    public static string? FindEmail(this ClaimsIdentity? identity)
    {
        return identity?.FindFirst(RamshaClaimsTypes.Email)?.Value;
    }

    /// <summary>
    /// Returns the first username claim value on the principal, or <see langword="null"/>.
    /// </summary>
    public static string? FindUsername(this ClaimsPrincipal? principal)
    {
        return principal?.FindFirst(RamshaClaimsTypes.Username)?.Value;
    }

    /// <summary>
    /// Returns the first username claim value on the identity, or <see langword="null"/>.
    /// </summary>
    public static string? FindUsername(this ClaimsIdentity? identity)
    {
        return identity?.FindFirst(RamshaClaimsTypes.Username)?.Value;
    }

    /// <summary>
    /// Returns the first user ID claim value on the principal, or <see langword="null"/>.
    /// </summary>
    public static string? FindUserId(this ClaimsPrincipal? principal)
    {
        return principal?.FindFirst(RamshaClaimsTypes.UserId)?.Value;
    }

    /// <summary>
    /// Returns the first user ID claim value converted to <typeparamref name="TId"/>, or <see langword="default"/>.
    /// </summary>
    public static TId? FindUserId<TId>(this ClaimsPrincipal? principal)
        where TId : IEquatable<TId>
    {
        var userId = principal?.FindFirst(RamshaClaimsTypes.UserId)?.Value;
        if (userId is not null)
        {
            return RamshaTypeHelpers.ConvertId<TId>(userId);
        }

        return default;
    }

    /// <summary>
    /// Returns the first user ID claim value converted to <typeparamref name="TId"/>, or <see langword="default"/>.
    /// </summary>
    public static TId? FindUserId<TId>(this ClaimsIdentity? identity)
        where TId : IEquatable<TId>
    {
        var userId = identity?.FindFirst(RamshaClaimsTypes.UserId)?.Value;
        if (userId is null)
        {
            return default;
        }

        return RamshaTypeHelpers.ConvertId<TId>(userId);
    }
}
