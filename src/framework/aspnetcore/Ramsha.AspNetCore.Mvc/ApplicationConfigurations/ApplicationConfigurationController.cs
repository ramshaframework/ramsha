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
    IApplicationConfigurationService configuration,
    IOptions<RamshaLocalizationEndpointOptions> localization) : ControllerBase
{
    [HttpGet]
    [HttpGet("~/api/application-configuration")] // Compatibility route.
    public virtual async Task<IActionResult> GetConfiguration(
        [FromQuery] string? culture = null,
        [FromQuery] bool includeLocalizationResources = false)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await configuration.GetAsync(culture, includeLocalizationResources);
        return result.Succeeded ? LocalizationEndpointSupport.Json(result.Value!) : StatusCode(result.GetHttpStatusCode());
    }

    // Compatibility alias: settings routes still belong to this controller.
    [HttpGet("~/api/localization/config")]
    public async Task<IActionResult> GetLocalizationConfiguration()
    {
        Response.Headers.CacheControl = "no-store";
        if (!localization.Value.Enabled) return NotFound();
        var denied = await LocalizationEndpointSupport.CheckAccess(HttpContext, localization.Value.ConfigAccess);
        if (denied != 200) return StatusCode(denied);
        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null) return StatusCode(503);
        var configuration = await reader.GetConfigurationAsync();
        return configuration.DefaultCulture is null
            ? StatusCode(503)
            : LocalizationEndpointSupport.Json(configuration);
    }
}
