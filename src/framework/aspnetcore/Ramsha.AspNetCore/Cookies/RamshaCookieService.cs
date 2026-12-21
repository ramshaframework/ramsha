using Microsoft.AspNetCore.Http;

namespace Ramsha.AspNetCore;

/// <summary>
/// Default <see cref="IRamshaCookieService"/> backed by <see cref="IHttpContextAccessor"/>.
/// </summary>
public class RamshaCookieService(IHttpContextAccessor httpContextAccessor) : IRamshaCookieService
{
    /// <inheritdoc />
    public void SetCookieValue(string key, string value, CookieOptions? options = null)
    {
        httpContextAccessor.HttpContext?.Response.Cookies.Append(key, value, options ?? new());
    }

    /// <inheritdoc />
    public void RemoveCookie(string key)
    {
        httpContextAccessor.HttpContext?.Response.Cookies.Delete(key);
    }

    /// <inheritdoc />
    public string? GetCookieValue(string key)
    {
        return httpContextAccessor.HttpContext?.Request.Cookies[key];
    }
}
