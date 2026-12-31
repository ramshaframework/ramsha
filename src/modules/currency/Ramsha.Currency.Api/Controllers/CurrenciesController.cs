using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ramsha;
using Ramsha.Currency.Contracts;
using Ramsha.Currency.Shared;
using Contracts = Ramsha.Currency.Contracts;

namespace Ramsha.Currency.Api;

[Authorize(CurrencyPermissions.Currencies.Default)]
public class CurrenciesController(
    ICurrencyService service
) : CurrencyApiControllerBase
{
    [Authorize(CurrencyPermissions.Currencies.Activate)]
    [HttpPut("{code}/activate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ActivateAsync(string code, CancellationToken cancellationToken = default)
    => RamshaResult(await service.ActivateAsync(code, cancellationToken));

    [Authorize(CurrencyPermissions.Currencies.Activate)]
    [HttpPut("{code}/deactivate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DeactivateAsync(string code, CancellationToken cancellationToken = default)
        => RamshaResult(await service.DeactivateAsync(code, cancellationToken));

    [HttpGet("{code}")]
    [ProducesResponseType(typeof(CurrencyDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CurrencyDto>> GetAsync(string code, CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetAsync(code, cancellationToken));

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CurrencyDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CurrencyDto>>> GetPagedAsync([FromQuery] PaginationParams paginationParams, CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetPagedAsync(paginationParams, cancellationToken));

    [Authorize(CurrencyPermissions.Currencies.Update)]
    [HttpPut("{code}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateAsync(string code, [FromBody] UpdateCurrencyInput input, CancellationToken cancellationToken = default)
        => RamshaResult(await service.UpdateAsync(code, input, cancellationToken));

    [Authorize(CurrencyPermissions.FunctionalCurrency.Manage)]
    [HttpPost("functional")]
    [ProducesResponseType(typeof(BaseCurrencySettingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BaseCurrencySettingDto>> SetFunctionalCurrencyAsync(
          [FromBody] SetBaseCurrencyInput input,
          CancellationToken cancellationToken = default)
          => RamshaResult(await service.SetBaseCurrencyAsync(input, cancellationToken));

    [HttpGet("functional")]
    [ProducesResponseType(typeof(BaseCurrencySettingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BaseCurrencySettingDto>> GetCurrentFunctionalCurrencyAsync(
        Guid? ownerId,
        CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetCurrentBaseCurrencyAsync(ownerId, cancellationToken));

    [HttpGet("functional/history")]
    [ProducesResponseType(typeof(IReadOnlyList<BaseCurrencySettingDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BaseCurrencySettingDto>>> GetFunctionalCurrencyHistoryAsync(
        Guid? ownerId,
        CancellationToken cancellationToken = default)
        => Ok(await service.GetBaseCurrencyHistoryAsync(ownerId, cancellationToken));

    [HttpGet("functional/at")]
    [ProducesResponseType(typeof(BaseCurrencySettingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BaseCurrencySettingDto>> GetFunctionalCurrencyAtAsync(
        Guid? ownerId,
        [FromQuery] DateTime atUtc,
        CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetBaseCurrencyAtAsync(ownerId, atUtc, cancellationToken));
}
