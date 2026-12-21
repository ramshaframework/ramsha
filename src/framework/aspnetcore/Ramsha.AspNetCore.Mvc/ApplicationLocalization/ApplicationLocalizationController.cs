using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Client localization bundles and merged resource reads, independent of translation administration.
/// </summary>
[ApiController]
[Route("api/localization")]
[AllowAnonymous] // The service and raw-read actions enforce configured resource access.
public class ApplicationLocalizationController(
    IApplicationLocalizationService service,
    IOptions<RamshaLocalizationEndpointOptions> options) : ControllerBase
{
    /// <summary>
    /// Returns the client localization bundle for the requested culture.
    /// </summary>
    [HttpGet]
    public virtual async Task<IActionResult> GetAsync([FromQuery] ApplicationLocalizationRequest input)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await service.GetAsync(input);
        return result.Succeeded ? LocalizationEndpointSupport.Json(result.Value!) : StatusCode(result.GetHttpStatusCode());
    }

    /// <summary>
    /// Read one merged resource, including its client-safe bases.
    /// </summary>
    [HttpGet("resources/{culture}/{resourceName}")]
    public async Task<IActionResult> GetResource(string culture, string resourceName)
    {
        NoStore();
        if (!options.Value.Enabled)
        {
            return NotFound();
        }

        var status = await LocalizationEndpointSupport.CheckResource(HttpContext.RequestServices, User, options.Value, resourceName);
        if (status != 200)
        {
            return StatusCode(status);
        }

        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null)
        {
            return StatusCode(503);
        }

        var resource = await reader.GetResourceAsync(resourceName, culture);
        return resource is null ? NotFound() : LocalizationEndpointSupport.Json(resource);
    }

    /// <summary>
    /// Load selected resources without partial responses, or all resources this caller may access.
    /// </summary>
    [HttpGet("resources")]
    public async Task<IActionResult> GetResources(
        [FromQuery] string? culture = null,
        [FromQuery] string[]? resourceNames = null)
    {
        NoStore();
        if (!options.Value.Enabled)
        {
            return NotFound();
        }

        if (options.Value.MaxResources < 1)
        {
            return StatusCode(503);
        }

        if (resourceNames is { Length: > 0 } &&
            (resourceNames.Length > options.Value.MaxResources || resourceNames.Any(string.IsNullOrWhiteSpace)))
        {
            return BadRequest();
        }

        string[] names;
        if (resourceNames is not { Length: > 0 })
        {
            var accessible = await LocalizationEndpointSupport.AccessibleResources(HttpContext, options.Value);
            if (accessible.Status != 200)
            {
                return StatusCode(accessible.Status);
            }

            names = accessible.Resources!.Keys.ToArray();
        }
        else
        {
            names = resourceNames.Distinct(StringComparer.Ordinal).ToArray();
            // Validate every requested resource before any text is loaded. Never
            // return a partial response silently omitting an explicit denial.
            foreach (var name in names)
            {
                var status = await LocalizationEndpointSupport.CheckResource(HttpContext.RequestServices, User, options.Value, name);
                if (status != 200)
                {
                    return StatusCode(status);
                }
            }
        }

        if (names.Length > options.Value.MaxResources)
        {
            return BadRequest();
        }

        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null)
        {
            return StatusCode(503);
        }

        var configuration = await reader.GetConfigurationAsync();
        if (configuration.DefaultCulture is null)
        {
            return StatusCode(503);
        }

        var selected = LocalizationEndpointSupport.SelectCulture(configuration, culture);
        if (selected is null)
        {
            return NotFound();
        }

        var resources = await reader.GetResourcesAsync(names, selected.Culture);
        return resources is null
            ? NotFound()
            : LocalizationEndpointSupport.Json(new RamshaLocalizationResourceBundle(selected.Culture, resources));
    }

    private void NoStore() => Response.Headers.CacheControl = "no-store";
}
