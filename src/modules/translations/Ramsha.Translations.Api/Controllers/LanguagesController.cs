using Ramsha.Translations.Shared;


using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;

namespace Ramsha.Translations.Api
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Authorize]
    public class LanguagesController(ILanguagesService service) : RamshaApiController
    {
    [Authorize(Policy = TranslationsPermissions.Languages.Default)]
        [HttpGet]
        public async Task<ActionResult<PagedResult<LanguageDto>>> GetPaged([FromQuery] PaginationParams paginationParams)
        => RamshaResult(await service.GetPaged(paginationParams));
    [Authorize(Policy = TranslationsPermissions.Languages.Create)]
        [HttpPost]
        public async Task<ActionResult<LanguageDto?>> Create(string culture, string? displayName = null)
        => RamshaResult(await service.Create(culture, displayName));
    [Authorize(Policy = TranslationsPermissions.Languages.Delete)]

        [HttpDelete("by-culture/{culture}")]
        public async Task<IActionResult> DeleteByCulture(string culture)
         => RamshaResult(await service.DeleteByCulture(culture));
    [Authorize(Policy = TranslationsPermissions.Languages.Default)]

        [HttpGet("by-culture/{culture}")]
        public async Task<ActionResult<LanguageDto?>> FindByCulture(string culture)
        => RamshaResult(await service.FindByCulture(culture));
    [Authorize(Policy = TranslationsPermissions.Languages.Activate)]

        [HttpPost("activate-by-culture/{culture}")]
        public async Task<IActionResult> ActivateByCulture(string culture)
        => RamshaResult(await service.ActivateByCulture(culture));
    [Authorize(Policy = TranslationsPermissions.Languages.Deactivate)]

        [HttpPost("deactivate-by-culture/{culture}")]
        public async Task<IActionResult> DeactivateByCulture(string culture)
        => RamshaResult(await service.DeactivateByCulture(culture));
    [Authorize(Policy = TranslationsPermissions.Languages.SetDefault)]

        [HttpPut("default-by-culture/{culture}")]
        public async Task<IActionResult> SetDefaultByCulture(string culture)
         => RamshaResult(await service.SetDefaultByCulture(culture));


    }
}
