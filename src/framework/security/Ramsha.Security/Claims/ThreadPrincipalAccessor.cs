using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Fallback <see cref="IPrincipalAccessor"/> reading from <see cref="Thread.CurrentPrincipal"/>.
/// Typically replaced by an <c>HttpContext</c>-backed accessor in ASP.NET Core hosts.
/// </summary>
public class ThreadPrincipalAccessor : PrincipalAccessorBase
{
    /// <inheritdoc />
    protected override ClaimsPrincipal GetClaimsPrincipal()
    {
        return (Thread.CurrentPrincipal as ClaimsPrincipal)!;
    }
}
