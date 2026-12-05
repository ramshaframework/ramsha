using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

[ApiController]
[Route("api/app-config")]
// The opt-in options and per-section/resource policies are evaluated explicitly.
[AllowAnonymous]
public class ApplicationConfigurationController(
    IOptions<RamshaApplicationConfigurationOptions> options,
    IOptions<RamshaLocalizationEndpointOptions> localization) : ControllerBase
{
    [HttpGet]
    [HttpGet("~/api/application-configuration")] // Compatibility route.
    public virtual async Task<IActionResult> GetConfiguration(
        [FromQuery] string? culture = null,
        [FromQuery] bool includeLocalizationResources = false)
    {
        Response.Headers.CacheControl = "no-store";
        if (!options.Value.IsEnabled) return NotFound();
        var status = await LocalizationEndpointSupport.CheckAccess(HttpContext, options.Value.EndpointAccess);
        if (status != 200) return StatusCode(status);

        // Application settings remain a separate document/controller, rather
        // than growing unrelated sections inside LocalizationController.
        RamshaClientLocalizationConfiguration? section = null;
        if (localization.Value.IsEnabled)
        {
            status = await LocalizationEndpointSupport.CheckAccess(HttpContext, localization.Value.ConfigurationAccess);
            // The document may be public while this section requires a policy.
            if (status is not (401 or 403))
            {
                if (status != 200) return StatusCode(status);
                var result = await LocalizationEndpointSupport.ReadConfiguration(
                    HttpContext, localization.Value, culture, includeLocalizationResources);
                if (result.Status != 200) return StatusCode(result.Status);
                section = result.Value;
            }
        }
        return LocalizationEndpointSupport.Json(new RamshaApplicationConfiguration { Localization = section });
    }

    // Compatibility alias: settings routes still belong to this controller.
    [HttpGet("~/api/localization/config")]
    public async Task<IActionResult> GetLocalizationConfiguration()
    {
        Response.Headers.CacheControl = "no-store";
        if (!localization.Value.IsEnabled) return NotFound();
        var denied = await LocalizationEndpointSupport.CheckAccess(HttpContext, localization.Value.ConfigurationAccess);
        if (denied != 200) return StatusCode(denied);
        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null) return StatusCode(503);
        var configuration = await reader.GetConfigurationAsync();
        return configuration.DefaultCulture is null
            ? StatusCode(503)
            : LocalizationEndpointSupport.Json(configuration);
    }
}
