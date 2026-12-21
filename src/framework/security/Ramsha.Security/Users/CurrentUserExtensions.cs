namespace Ramsha.Security.Users;

/// <summary>
/// Convenience extension methods for extracting claim values from <see cref="ICurrentUser"/>.
/// </summary>
public static class CurrentUserExtensions
{
    /// <summary>
    /// Returns the first claim value matching <paramref name="claimType"/>, or <see langword="null"/>.
    /// </summary>
    public static string? FindClaimValue(this ICurrentUser currentUser, string claimType)
    {
        return currentUser.FindClaim(claimType)?.Value;
    }

    /// <summary>
    /// Returns all claim values matching <paramref name="claimType"/>.
    /// </summary>
    public static string[] GetClaimsValues(this ICurrentUser currentUser, string claimType)
    {
        return [.. currentUser.GetClaims(claimType).Select(x => x.Value)];
    }
}
