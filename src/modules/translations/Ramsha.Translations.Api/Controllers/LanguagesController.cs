

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Translations.Contracts;

namespace Ramsha.Translations.Api
{
    public class LanguagesController(ILanguagesService service) : RamshaApiController
    {
        [HttpGet]
        public async Task<ActionResult<PagedResult<LanguageDto>>> GetPaged([FromQuery] PaginationParams paginationParams)
        => RamshaResult(await service.GetPaged(paginationParams));
        [Authorize(Policy = TranslationsAuthorizationPolicies.Manage)]
        [HttpPost]
        public async Task<ActionResult<LanguageDto?>> Create(string culture, string? displayName = null)
        => RamshaResult(await service.Create(culture, displayName));

        [Authorize(Policy = TranslationsAuthorizationPolicies.Manage)]
        [HttpDelete("by-culture/{culture}")]
        public async Task<IActionResult> DeleteByCulture(string culture)
         => RamshaResult(await service.DeleteByCulture(culture));

        [HttpGet("by-culture/{culture}")]
        public async Task<ActionResult<LanguageDto?>> FindByCulture(string culture)
        => RamshaResult(await service.FindByCulture(culture));

        [Authorize(Policy = TranslationsAuthorizationPolicies.Manage)]
        [HttpPost("activate-by-culture/{culture}")]
        public async Task<IActionResult> ActivateByCulture(string culture)
        => RamshaResult(await service.ActivateByCulture(culture));

        [Authorize(Policy = TranslationsAuthorizationPolicies.Manage)]
        [HttpPost("deactivate-by-culture/{culture}")]
        public async Task<IActionResult> DeactivateByCulture(string culture)
        => RamshaResult(await service.DeactivateByCulture(culture));

        [Authorize(Policy = TranslationsAuthorizationPolicies.Manage)]
        [HttpPut("default-by-culture/{culture}")]
        public async Task<IActionResult> SetDefaultByCulture(string culture)
         => RamshaResult(await service.SetDefaultByCulture(culture));


    }
}
