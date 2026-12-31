using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface IExchangeRateStore
{
    Task<RamshaResult<bool>> AddAsync(AddExchangeRateInput input, string provider, CancellationToken ct = default);
    Task<RamshaResult<ExchangeRatesAddedInfo>> AddAsync(IEnumerable<AddExchangeRateInput> inputs, string provider, CancellationToken ct = default);
    Task<decimal?> GetRateAsync(SingleExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, decimal?>> GetRatesAsync(MultiExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default);

}
