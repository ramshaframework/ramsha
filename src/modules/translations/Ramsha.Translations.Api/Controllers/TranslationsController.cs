using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;

namespace Ramsha.Translations.Api;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = TranslationsAuthorizationPolicies.Manage)]
public class TranslationsController(ITranslationsService service) : RamshaApiController
{
    [HttpGet("resources")]
    public async Task<ActionResult<IReadOnlyList<LocalizationResourceDto>>> GetAllResources()
        => RamshaResult(await service.GetAllResources());

    /// <summary>Database rows by default; merged editor entries when resourceName and culture are supplied.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<TranslationDto>>> GetAll(
        [FromQuery] PaginationParams paginationParams,
        [FromQuery] string? resourceName = null,
        [FromQuery] string? culture = null,
        [FromQuery] string? search = null)
    {
        if (!Request.Query.ContainsKey("resourceName") && !Request.Query.ContainsKey("culture") && !Request.Query.ContainsKey("search"))
            return RamshaResult(await service.GetAll(paginationParams));
        if (string.IsNullOrWhiteSpace(resourceName) || string.IsNullOrWhiteSpace(culture))
            return BadRequest("Both resourceName and culture are required for merged translation reads.");
        var editor = HttpContext.RequestServices.GetRequiredService<ITranslationEditorService>();
        return RamshaResult(await editor.GetAsync(resourceName, culture, paginationParams, search));
    }

    /// <summary>Save a JSON body or legacy query parameters through the same transactional service.</summary>
    [HttpPut]
    public async Task<ActionResult<TranslationDto?>> SetAsync(
        [FromQuery] string? key = null,
        [FromQuery] string? value = null,
        [FromQuery] string? resourceName = null,
        [FromQuery] string? culture = null,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SetTranslationRequest? input = null)
    {
        // A supplied JSON object is authoritative: never merge missing fields
        // with query values. Reject JSON null rather than falling back to query.
        if (input is null && HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true)
            return BadRequest("A translation object is required.");
        input ??= new SetTranslationRequest
        {
            Key = key!, Value = value!, ResourceName = resourceName!, Culture = culture!
        };
        if (!TryValidateModel(input)) return ValidationProblem(ModelState);
        return RamshaResult(await service.SetAsync(input.Key, input.Value, input.ResourceName, input.Culture));
    }
}
