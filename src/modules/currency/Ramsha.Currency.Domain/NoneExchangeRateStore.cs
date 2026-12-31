using Microsoft.Extensions.Logging;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

partial class NoneExchangeRateStore(ILogger<NoneExchangeRateStore> logger) : IExchangeRateStore
{
    public Task<RamshaResult<bool>> AddAsync(AddExchangeRateInput input, string provider, CancellationToken ct = default)
    {
        logger.LogInformation(
            $"simulate AddAsync for ExchangeRate : {input.From}→{input.To}" +
            $"via provider '{provider}'"
            );

        return Task.FromResult<RamshaResult<bool>>(true);
    }

    public Task<RamshaResult<ExchangeRatesAddedInfo>> AddAsync(IEnumerable<AddExchangeRateInput> input, string provider, CancellationToken ct = default)
    {
        foreach (var i in input)
        {
            logger.LogInformation(
             $"simulate AddRangeAsync for ExchangeRate : {i.From}→{i.To}" +
             $"via provider '{provider}'"
             );
        }

        return Task.FromResult<RamshaResult<ExchangeRatesAddedInfo>>(new ExchangeRatesAddedInfo(0, 0));
    }

    public Task<decimal?> GetRateAsync(SingleExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    {
        return Task.FromResult<decimal?>(null);
    }

    public Task<IReadOnlyDictionary<string, decimal?>> GetRatesAsync(MultiExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    {
        return Task.FromResult<IReadOnlyDictionary<string, decimal?>>(new Dictionary<string, decimal?>());

    }
}
