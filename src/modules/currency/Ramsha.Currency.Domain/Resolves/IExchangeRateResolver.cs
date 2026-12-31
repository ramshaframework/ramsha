using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface IExchangeRateResolver
{
    Task<RamshaResult<decimal?>> ResolverAsync(SingleExchangeRateQueryParams query,
    string? provider = null,
        CancellationToken ct = default);

    Task<RamshaResult<IReadOnlyDictionary<string, decimal>>> ResolverAsync(MultiExchangeRateQueryParams query,
    string? provider = null,
     CancellationToken ct = default);

}
