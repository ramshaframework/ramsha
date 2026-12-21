using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Api;

/// <summary>
/// API controller for browsing localization resources and editing dynamic translation overrides.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class TranslationsController(ITranslationsService service) : RamshaApiController
{
    /// <summary>Returns all registered localization resource definitions.</summary>
    [Authorize(Policy = TranslationsPermissions.Texts.Default)]
    [HttpGet("resources")]
    public async Task<ActionResult<IReadOnlyList<LocalizationResourceDto>>> GetAllResources()
        => RamshaResult(await service.GetAllResources());

    /// <summary>Returns a paged list of persisted translation overrides.</summary>
    [Authorize(Policy = TranslationsPermissions.Texts.Default)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<TranslationDto>>> GetAll([FromQuery] PaginationParams paginationParams)
        => RamshaResult(await service.GetAll(paginationParams));

    /// <summary>
    /// Merged values, JSON baseline and exact resource/culture DB overrides for the editor.
    /// </summary>
    [Authorize(Policy = TranslationsPermissions.Texts.Default)]
    [HttpGet("editor")]
    public async Task<IActionResult> GetEditor(
        [FromServices] ITranslationEditorService editor,
        [FromQuery] string resourceName,
        [FromQuery] string culture,
        [FromQuery] PaginationParams pagination,
        [FromQuery] string? search = null,
        [FromQuery] string? baseCulture = null,
        [FromQuery] bool onlyEmpty = false)
    {
        Response.Headers.CacheControl = "no-store";
        if (baseCulture is not null)
        {
            return RamshaResult(await editor.GetListAsync(new(resourceName, baseCulture, culture, pagination, search, onlyEmpty)));
        }

        if (onlyEmpty)
        {
            return BadRequest("baseCulture is required for onlyEmpty filtering.");
        }

        return RamshaResult(await editor.GetAsync(resourceName, culture, pagination, search));
    }

    /// <summary>
    /// JSON-body save using the existing transactional/invalidation path.
    /// </summary>
    [Authorize(Policy = TranslationsPermissions.Texts.Update)]
    [HttpPut("entry")]
    public async Task<ActionResult<TranslationDto?>> SetEntry([FromBody] SetTranslationRequest input)
        => RamshaResult(await service.SetAsync(input.Key, input.Value, input.ResourceName, input.Culture));

    /// <summary>
    /// Restore normal static/inherited localization by deleting the selected DB override.
    /// </summary>
    [Authorize(Policy = TranslationsPermissions.Texts.Restore)]
    [HttpDelete("entry")]
    public async Task<IActionResult> RestoreEntry(
        [FromServices] ITranslationEditorService editor,
        [FromQuery] string resourceName,
        [FromQuery] string culture,
        [FromQuery] string key)
        => RamshaResult(await editor.RestoreAsync(resourceName, culture, key));

    /// <summary>Sets or updates a translation override via query/form parameters.</summary>
    [Authorize(Policy = TranslationsPermissions.Texts.Update)]
    [HttpPut]
    public async Task<ActionResult<TranslationDto?>> SetAsync(string key, string value, string resourceName, string culture)
        => RamshaResult(await service.SetAsync(key, value, resourceName, culture));
}
