using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Ramsha.Security.Claims;

namespace Ramsha.AspNetCore.Security.Claims;

/// <summary>
/// <see cref="IPrincipalAccessor"/> reading the current principal from <see cref="HttpContext.User"/>,
/// falling back to the thread principal when no HTTP context is active.
/// </summary>
public class HttpPrincipalAccessor : ThreadPrincipalAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="HttpPrincipalAccessor"/>.
    /// </summary>
    public HttpPrincipalAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <inheritdoc />
    protected override ClaimsPrincipal GetClaimsPrincipal()
    {
        return _httpContextAccessor.HttpContext?.User ?? base.GetClaimsPrincipal();
    }
}
