using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public enum RateValueResolverStatus { Found, NotFound, Error }

public interface IProviderRateValueResolver
{
    string ProviderCode { get; }
    string? PivotCurrency { get; }
    Task<SingleRateValueResolverResult> ResolverAsync(SingleExchangeRateQueryParams query, CancellationToken ct = default);

    Task<MultiRateValueResolverResult> ResolverAsync(MultiExchangeRateQueryParams query, CancellationToken ct = default);
}
