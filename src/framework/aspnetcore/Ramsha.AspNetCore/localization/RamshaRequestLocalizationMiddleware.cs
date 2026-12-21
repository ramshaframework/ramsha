using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ramsha.AspNetCore;

/// <summary>
/// Middleware resolving per-request localization options dynamically and persisting
/// query-string culture selections into the ASP.NET Core culture cookie.
/// </summary>
public class RamshaRequestLocalizationMiddleware(
    RequestDelegate next,
    ILoggerFactory loggerFactory,
    IRamshaRequestLocalizationOptionsProvider optionsProvider)
{
    /// <summary>HttpContext.Items key used to suppress automatic culture cookie persistence.</summary>
    public const string HttpContextItemName = "__RamshaCultureCookie";

    /// <summary>Executes request localization for the current HTTP request.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var middleware = new RequestLocalizationMiddleware(
            next,
            new OptionsWrapper<RequestLocalizationOptions>(
                await optionsProvider.GetOptionsAsync()),
            loggerFactory);

        context.Response.OnStarting(() =>
        {
            if (context.Items[HttpContextItemName] == null)
            {
                var requestCultureFeature = context.Features.Get<IRequestCultureFeature>();
                if (requestCultureFeature?.Provider is QueryStringRequestCultureProvider)
                {
                    context.SetCookieValue(
                        CookieRequestCultureProvider.DefaultCookieName,
                        CookieRequestCultureProvider.MakeCookieValue(requestCultureFeature.RequestCulture),
                        new CookieOptions
                        {
                            IsEssential = true,
                            Expires = DateTime.Now.AddYears(2)
                        });
                }
            }

            return Task.CompletedTask;
        });

        await middleware.Invoke(context);
    }
}
