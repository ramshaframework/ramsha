using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ramsha.AspNetCore.Mvc;

[ApiController]
[Route("api/configuration")]
// The opt-in options and per-section/resource policies are evaluated explicitly.
[AllowAnonymous]
public class ApplicationConfigurationController(
    IApplicationConfigurationService configuration) : ControllerBase
{
    [HttpGet]
    public virtual async Task<IActionResult> GetConfiguration(
        [FromQuery] string? culture = null,
        [FromQuery] bool includeLocalizationResources = false)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await configuration.GetAsync(culture, includeLocalizationResources);
        return result.Succeeded ? LocalizationEndpointSupport.Json(result.Value!) : StatusCode(result.GetHttpStatusCode());
    }
}
