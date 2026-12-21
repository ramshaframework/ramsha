using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Api;

/// <summary>
/// API controller for managing supported languages and selecting the default culture.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class LanguagesController(ILanguagesService service) : RamshaApiController
{
    /// <summary>Returns a paged list of languages.</summary>
    [Authorize(Policy = TranslationsPermissions.Languages.Default)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<LanguageDto>>> GetPaged([FromQuery] PaginationParams paginationParams)
        => RamshaResult(await service.GetPaged(paginationParams));

    /// <summary>Creates a new language entry for the given culture.</summary>
    [Authorize(Policy = TranslationsPermissions.Languages.Create)]
    [HttpPost]
    public async Task<ActionResult<LanguageDto?>> Create(string culture, string? displayName = null)
        => RamshaResult(await service.Create(culture, displayName));

    /// <summary>Deletes a non-default language identified by culture.</summary>
    [Authorize(Policy = TranslationsPermissions.Languages.Delete)]
    [HttpDelete("by-culture/{culture}")]
    public async Task<IActionResult> DeleteByCulture(string culture)
        => RamshaResult(await service.DeleteByCulture(culture));

    /// <summary>Finds a language entry by its culture code.</summary>
    [Authorize(Policy = TranslationsPermissions.Languages.Default)]
    [HttpGet("by-culture/{culture}")]
    public async Task<ActionResult<LanguageDto?>> FindByCulture(string culture)
        => RamshaResult(await service.FindByCulture(culture));

    /// <summary>Activates a language so it becomes available to clients.</summary>
    [Authorize(Policy = TranslationsPermissions.Languages.Activate)]
    [HttpPost("activate-by-culture/{culture}")]
    public async Task<IActionResult> ActivateByCulture(string culture)
        => RamshaResult(await service.ActivateByCulture(culture));

    /// <summary>Deactivates a non-default language.</summary>
    [Authorize(Policy = TranslationsPermissions.Languages.Deactivate)]
    [HttpPost("deactivate-by-culture/{culture}")]
    public async Task<IActionResult> DeactivateByCulture(string culture)
        => RamshaResult(await service.DeactivateByCulture(culture));

    /// <summary>Sets an active language as the system default culture.</summary>
    [Authorize(Policy = TranslationsPermissions.Languages.SetDefault)]
    [HttpPut("default-by-culture/{culture}")]
    public async Task<IActionResult> SetDefaultByCulture(string culture)
        => RamshaResult(await service.SetDefaultByCulture(culture));
}
