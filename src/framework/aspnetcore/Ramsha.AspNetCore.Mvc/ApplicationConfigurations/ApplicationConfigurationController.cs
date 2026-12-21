using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Serves the client application bootstrap configuration document.
/// </summary>
[ApiController]
[Route("api/configuration")]
// The opt-in options and per-section/resource policies are evaluated explicitly.
[AllowAnonymous]
public class ApplicationConfigurationController(
    IApplicationConfigurationService configuration) : ControllerBase
{
    /// <summary>
    /// Returns the bootstrap configuration, optionally including localization resource texts.
    /// </summary>
    /// <param name="culture">Optional explicit culture name.</param>
    /// <param name="includeLocalizationResources">Whether to inline localized resource strings.</param>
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
