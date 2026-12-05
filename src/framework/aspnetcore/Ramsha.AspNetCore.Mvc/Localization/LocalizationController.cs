using System.Text.Json;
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
    // Never apply a host's dictionary-key naming policy to translation keys.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet("config")]
    public async Task<IActionResult> GetConfiguration()
    {
        NoStore();
        if (!options.Value.Enabled) return NotFound();
        var denied = await CheckAccess(options.Value.Configuration);
        if (denied is not null) return denied;
        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null) return StatusCode(503);
        var configuration = await reader.GetConfigurationAsync();
        return configuration.DefaultCulture is null
            ? StatusCode(503)
            : new JsonResult(configuration, JsonOptions);
    }

    [HttpGet("resources/{culture}/{resourceName}")]
    public async Task<IActionResult> GetResource(string culture, string resourceName)
    {
        NoStore();
        if (!options.Value.Enabled || !options.Value.Resources.TryGetValue(resourceName, out var access))
            return NotFound();
        var denied = await CheckAccess(access);
        if (denied is not null) return denied;
        var reader = HttpContext.RequestServices.GetService<IRamshaLocalizationReader>();
        if (reader is null) return StatusCode(503);
        var resource = await reader.GetResourceAsync(resourceName, culture);
        return resource is null ? NotFound() : new JsonResult(resource, JsonOptions);
    }

    private async Task<IActionResult?> CheckAccess(RamshaLocalizationEndpointAccess access)
    {
        var authenticated = User.Identities.Any(identity => identity.IsAuthenticated);
        if (!access.AllowAnonymous && !authenticated) return Unauthorized();
        if (access.PolicyName is not null)
        {
            // Missing authorization registration fails closed, never exposes data.
            var authorization = HttpContext.RequestServices.GetService<IAuthorizationService>();
            if (authorization is null) return StatusCode(503);
            var result = await authorization.AuthorizeAsync(User, resource: null, policyName: access.PolicyName);
            if (!result.Succeeded) return StatusCode(authenticated ? 403 : 401);
        }
        return null;
    }

    private void NoStore() => Response.Headers.CacheControl = "no-store";
}
