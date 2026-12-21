using Microsoft.AspNetCore.Http;

namespace Ramsha.AspNetCore;

/// <summary>
/// Convenience extensions for cookie manipulation and API request detection on <see cref="HttpContext"/> / <see cref="HttpRequest"/>.
/// </summary>
public static class HttpContextExtensions
{
    /// <summary>Appends a cookie to the response.</summary>
    public static void SetCookieValue(this HttpContext httpContext, string key, string value, CookieOptions? options = null)
    {
        httpContext?.Response.Cookies.Append(key, value, options ?? new());
    }

    /// <summary>Deletes a cookie via the response.</summary>
    public static void RemoveCookie(this HttpContext httpContext, string key)
    {
        httpContext?.Response.Cookies.Delete(key);
    }

    /// <summary>Reads a cookie value from the request.</summary>
    public static string? GetCookieValue(this HttpContext httpContext, string key)
    {
        return httpContext?.Request.Cookies[key];
    }

    /// <summary>
    /// Returns <see langword="true"/> when the request targets a JSON API or XMLHttpRequest endpoint.
    /// </summary>
    public static bool IsApiRequest(this HttpRequest request)
    {
        if (request.Headers.TryGetValue("Accept", out var acceptHeaders))
        {
            if (acceptHeaders.Any(h => h.Contains("application/json", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        if (!string.IsNullOrEmpty(request.ContentType) && request.ContentType.Contains("application/json", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (request.Headers.TryGetValue("X-Requested-With", out var xRequestedWith))
        {
            if (xRequestedWith.Any(h => h.Equals("XMLHttpRequest", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }
}
