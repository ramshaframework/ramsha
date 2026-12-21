using Microsoft.AspNetCore.Http;

namespace Ramsha.AspNetCore;

/// <summary>
/// Abstraction for reading, writing, and removing HTTP cookies for the current request.
/// </summary>
public interface IRamshaCookieService
{
    /// <summary>Writes a cookie to the current HTTP response.</summary>
    void SetCookieValue(string key, string value, CookieOptions? options = null);

    /// <summary>Reads a cookie value from the current HTTP request.</summary>
    string? GetCookieValue(string key);

    /// <summary>Deletes a cookie via the current HTTP response.</summary>
    void RemoveCookie(string key);
}
