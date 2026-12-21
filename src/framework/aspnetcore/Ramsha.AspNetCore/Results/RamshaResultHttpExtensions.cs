using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.AspNetCore;

/// <summary>
/// HTTP status mapping and error localization helpers for <see cref="IRamshaResult"/>.
/// </summary>
public static class RamshaResultHttpExtensions
{
    /// <summary>
    /// Maps non-HTTP result statuses to a valid transport status.
    /// </summary>
    public static int GetHttpStatusCode(this IRamshaResult result)
    {
        var status = (int)result.Status;
        if (result is IRamshaErrorResult)
        {
            return status is >= 400 and <= 599 ? status : StatusCodes.Status500InternalServerError;
        }

        return status is >= 200 and <= 599
            ? status
            : result.Succeeded ? StatusCodes.Status200OK : StatusCodes.Status500InternalServerError;
    }

    /// <summary>
    /// Creates a localized response snapshot using the request's services/culture.
    /// </summary>
    public static RamshaErrorResult LocalizeForResponse(this IRamshaErrorResult error, HttpContext context)
        => context.RequestServices?.GetService<IRamshaErrorLocalizer>()?.Localize(error)
            ?? error.WithLocalizedMessages(code => code);
}
