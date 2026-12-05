using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>Raw localization data for browser clients, independent of the Translations module.</summary>
[ApiController]
[Route("api/localization")]
// Access is checked per options below, including named policies. This permits
// explicitly public login resources in hosts with an authorization fallback policy.
[AllowAnonymous]
public class LocalizationController(IOptions<RamshaLocalizationEndpointOptions> options) : ControllerBase
{
    [HttpGet("resources/{culture}/{resourceName}")]
    public async Task<IActionResult> GetResource(string culture, string resourceName)
    {
        NoStore();
        if (!options.Value.IsEnabled || !options.Value.ResourceAccess.TryGetValue(resourceName, out var access))
            return NotFound();
        var denied = await LocalizationEndpointSupport.CheckAccess(HttpContext, access);
        if (denied != 200) return StatusCode(denied);
        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null) return StatusCode(503);
        var resource = await reader.GetResourceAsync(resourceName, culture);
        return resource is null ? NotFound() : LocalizationEndpointSupport.Json(resource);
    }

    /// <summary>Load selected resources without partial responses, or all resources this caller may access.</summary>
    [HttpGet("resources")]
    public async Task<IActionResult> GetResources(
        [FromQuery] string? culture = null,
        [FromQuery] string[]? resourceNames = null)
    {
        NoStore();
        if (!options.Value.IsEnabled) return NotFound();
        if (options.Value.MaxResourcesPerRequest < 1) return StatusCode(503);
        if (resourceNames is { Length: > 0 } &&
            (resourceNames.Length > options.Value.MaxResourcesPerRequest || resourceNames.Any(string.IsNullOrWhiteSpace)))
            return BadRequest();
        string[] names;
        if (resourceNames is not { Length: > 0 })
        {
            var accessible = await LocalizationEndpointSupport.AccessibleResources(HttpContext, options.Value);
            if (accessible.Status != 200) return StatusCode(accessible.Status);
            names = accessible.Resources!.Keys.ToArray();
        }
        else
        {
            names = resourceNames.Distinct(StringComparer.Ordinal).ToArray();
            // Validate every requested resource before any text is loaded. Never
            // return a partial response silently omitting an explicit denial.
            foreach (var name in names)
            {
                if (!options.Value.ResourceAccess.TryGetValue(name, out var access)) return NotFound();
                var denied = await LocalizationEndpointSupport.CheckAccess(HttpContext, access);
                if (denied != 200) return StatusCode(denied);
            }
        }
        if (names.Length > options.Value.MaxResourcesPerRequest) return BadRequest();
        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null) return StatusCode(503);
        var configuration = await reader.GetConfigurationAsync();
        if (configuration.DefaultCulture is null) return StatusCode(503);
        var selected = LocalizationEndpointSupport.SelectCulture(configuration, culture);
        if (selected is null) return NotFound();
        var resources = await reader.GetResourcesAsync(names, selected.Culture);
        return resources is null ? NotFound()
            : LocalizationEndpointSupport.Json(new RamshaLocalizationResourceBundle(selected.Culture, resources));
    }

    private void NoStore() => Response.Headers.CacheControl = "no-store";
}
