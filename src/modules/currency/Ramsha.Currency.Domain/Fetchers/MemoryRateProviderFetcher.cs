using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class MemoryRateProviderFetcher() : RateProviderFetcher("M")
{
    private IReadOnlyList<FetchedRate> GetDefaultRates()
    {
        return [
            new FetchedRate(
                CurrencyCodes.USD,
                CurrencyCodes.YER,
                0.001887m,
                new DateOnly(2026,10,29),
                RateType.Spot
                ),
            new FetchedRate(
                CurrencyCodes.USD,
                CurrencyCodes.SAR,
                0.27m,
                new DateOnly(2026,10,29),
                RateType.Spot
                ),
            new FetchedRate(
                CurrencyCodes.USD,
                CurrencyCodes.EUR,
                1.11m,
                new DateOnly(2026,10,29),
                RateType.Spot
                ),
            new FetchedRate(
                CurrencyCodes.USD,
                CurrencyCodes.TST,
                0.5m,
                new DateOnly(2026,10,29),
                RateType.Spot
                )
        ];
    }
    public override Task<IReadOnlyList<FetchedRate>> FetchAsync(CancellationToken ct = default)
    {
        return Task.FromResult(GetDefaultRates());
    }
}
