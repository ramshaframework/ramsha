using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ramsha.AspNetCore.Mvc;

[ApiController]
[Route("api/app-localization")]
[AllowAnonymous] // The service enforces configured configuration/resource access.
public class ApplicationLocalizationController(IApplicationLocalizationService service) : ControllerBase
{
    [HttpGet]
    public virtual async Task<IActionResult> GetAsync([FromQuery] ApplicationLocalizationRequest input)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await service.GetAsync(input);
        return result.Succeeded ? LocalizationEndpointSupport.Json(result.Value!) : StatusCode(result.GetHttpStatusCode());
    }
}
