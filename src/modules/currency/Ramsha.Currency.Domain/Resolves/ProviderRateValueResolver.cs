using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public abstract class ProviderRateValueResolver(
    string providerCode,
    IExchangeRateStore store
    ) : IProviderRateValueResolver
{
    public string ProviderCode => providerCode;
    public string? PivotCurrency => GetPivotCurrency();
    public virtual string? GetPivotCurrency() => "USD";

    public async virtual Task<SingleRateValueResolverResult> ResolverAsync(SingleExchangeRateQueryParams query, CancellationToken ct = default)
    {
        try
        {
            var rate = await store.GetRateAsync(query, ProviderCode, ct);
            if (rate.HasValue)
            {
                return new SingleRateValueResolverResult(RateValueResolverStatus.Found, rate);
            }

            return new SingleRateValueResolverResult(RateValueResolverStatus.NotFound);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new SingleRateValueResolverResult(RateValueResolverStatus.Error, Error: ex.Message);
        }

    }
    public async virtual Task<MultiRateValueResolverResult> ResolverAsync(MultiExchangeRateQueryParams query, CancellationToken ct = default)
    {
        try
        {
            var rates = await store.GetRatesAsync(query, ProviderCode, ct);
            if (rates.Any())
            {
                return new MultiRateValueResolverResult(RateValueResolverStatus.Found, rates);
            }

            return new MultiRateValueResolverResult(RateValueResolverStatus.NotFound);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new MultiRateValueResolverResult(RateValueResolverStatus.Error, Error: ex.Message);
        }
    }
}
