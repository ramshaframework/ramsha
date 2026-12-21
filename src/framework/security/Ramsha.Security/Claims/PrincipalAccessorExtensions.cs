using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Convenience overloads for temporarily overriding the ambient principal on <see cref="IPrincipalAccessor"/>.
/// </summary>
public static class PrincipalAccessorExtensions
{
    /// <summary>
    /// Temporarily sets the ambient principal to an identity containing a single <paramref name="claim"/>.
    /// </summary>
    public static IDisposable Change(this IPrincipalAccessor currentPrincipalAccessor, Claim claim)
    {
        return currentPrincipalAccessor.Change(new[] { claim });
    }

    /// <summary>
    /// Temporarily sets the ambient principal to an identity containing <paramref name="claims"/>.
    /// </summary>
    public static IDisposable Change(this IPrincipalAccessor currentPrincipalAccessor, IEnumerable<Claim> claims)
    {
        return currentPrincipalAccessor.Change(new ClaimsIdentity(claims));
    }

    /// <summary>
    /// Temporarily sets the ambient principal to a <see cref="ClaimsPrincipal"/> wrapping <paramref name="claimsIdentity"/>.
    /// </summary>
    public static IDisposable Change(this IPrincipalAccessor currentPrincipalAccessor, ClaimsIdentity claimsIdentity)
    {
        return currentPrincipalAccessor.Change(new ClaimsPrincipal(claimsIdentity));
    }
}
