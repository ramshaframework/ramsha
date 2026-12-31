using Ramsha;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Contracts;


public record GetRateQuery(
    string? From, string To, DateOnly? OnDate = null, RateType RateType = RateType.Spot, string? Provider = null
);

public interface IExchangeRateService
{
    Task<RamshaResult<ExchangeRateDto>> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<RamshaResult<ExchangeRateDto>> AddAsync(AddExchangeRateInput input, CancellationToken cancellationToken = default);

    Task<PagedResult<ExchangeRateDto>> GetPagedAsync(PaginationParams paginationParams, CancellationToken cancellationToken = default);
    Task<RamshaResult<SingleRateValueDto>> GetRateAsync(
        GetRateQuery query,
        Guid? ownerId = null,
        CancellationToken cancellationToken = default);

    Task<RamshaResult<MultiRateValueDto>> GetRatesAsync(
    GetRateQuery query,
    Guid? ownerId = null,
    CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RateProviderDto>> GetProvidersAsync(
        CancellationToken cancellationToken = default);


    Task<IRamshaResult> ActivateProviderAsync(string code, CancellationToken cancellationToken = default);
    Task<IRamshaResult> DeactivateProviderAsync(string code, CancellationToken cancellationToken = default);

}
