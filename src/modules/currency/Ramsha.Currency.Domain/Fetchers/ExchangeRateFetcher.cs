using Microsoft.Extensions.Logging;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class ExchangeRateFetcher(
    IRateProviderFetcherManager providerFetcherManager,
    IExchangeRateStore rateStore,
   IRateFetchLogStore fetchLogStore,
    ILogger<ExchangeRateFetcher> logger) : IExchangeRateFetcher
{
    public async Task<IRamshaResult> FetchAsync(string provider, CancellationToken ct)
    {
        var providerFetcher = providerFetcherManager.Fetchers.FirstOrDefault(x => x.ProviderCode == provider);
        if (providerFetcher is null)
        {
            logger.LogError("no providerFetcher registered for provider code '{Code}'", provider);
            return RamshaResults.Invalid(code: CurrencyErrorCodes.FetcherNotFound, arguments: [provider]);
        }

        var log = FetchLogInfo.Start(provider);

        try
        {
            var fetchedRates = await providerFetcher.FetchAsync(ct);

            var addRatesResult = await rateStore.AddAsync(
                fetchedRates.Select(x =>
                new AddExchangeRateInput(x.From, x.To, x.Rate, x.EffectiveDate, x.RateType)),
                provider,
                ct
                );

            if (!addRatesResult.Succeeded)
            {
                return addRatesResult.Error;
            }

            await fetchLogStore.AddAsync(log.Complete(addRatesResult.Value!.Inserted, addRatesResult.Value!.Skipped), ct);

            return RamshaResults.Success();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fetch failed for provider {Code}.", provider);
            await fetchLogStore.AddAsync(log.Fail(ex.Message), ct);
            return RamshaResults.Invalid(code: CurrencyErrorCodes.FetchFailed, arguments: [provider]);
        }
    }
}
