using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ramsha;
using Ramsha.Currency.Contracts;
using Ramsha.Currency.Shared;
using Contracts = Ramsha.Currency.Contracts;

namespace Ramsha.Currency.Api;

[Authorize(CurrencyPermissions.ExchangeRates.Default)]
public class ExchangeRatesController(
     IExchangeRateService service
) : CurrencyApiControllerBase
{
    [Authorize(CurrencyPermissions.ExchangeRates.ManageProviders)]
    [HttpPut("providers/{code}/activate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ActivateProviderAsync(string code, CancellationToken cancellationToken = default)
      => RamshaResult(await service.ActivateProviderAsync(code, cancellationToken));

    [Authorize(CurrencyPermissions.ExchangeRates.ManageProviders)]
    [HttpPut("providers/{code}/deactivate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DeactivateProviderAsync(string code, CancellationToken cancellationToken = default)
        => RamshaResult(await service.DeactivateProviderAsync(code, cancellationToken));

    [HttpGet("providers")]
    [ProducesResponseType(typeof(IReadOnlyList<RateProviderDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RateProviderDto>>> GetProvidersAsync(CancellationToken cancellationToken = default)
        => Ok(await service.GetProvidersAsync(cancellationToken));


    [Authorize(CurrencyPermissions.ExchangeRates.Create)]
    [HttpPost]
    [ProducesResponseType(typeof(ExchangeRateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExchangeRateDto>> AddAsync([FromBody] Contracts.AddExchangeRateInput input, CancellationToken cancellationToken = default)
        => RamshaResult(await service.AddAsync(input, cancellationToken));

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ExchangeRateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExchangeRateDto>> GetAsync(Guid id, CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetAsync(id, cancellationToken));

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ExchangeRateDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ExchangeRateDto>>> GetPagedAsync([FromQuery] PaginationParams paginationParams, CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetPagedAsync(paginationParams, cancellationToken));

    [HttpGet("rate")]
    [ProducesResponseType(typeof(SingleRateValueDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SingleRateValueDto>> GetRateAsync([FromQuery] GetRateQuery query, [FromQuery] Guid? ownerId = null, CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetRateAsync(query, ownerId, cancellationToken));

    [HttpGet("rates")]
    [ProducesResponseType(typeof(MultiRateValueDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MultiRateValueDto>> GetRatesAsync([FromQuery] GetRateQuery query, [FromQuery] Guid? ownerId = null, CancellationToken cancellationToken = default)
        => RamshaResult(await service.GetRatesAsync(query, ownerId, cancellationToken));
}
