using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface ICrossRateCalculator
{
    Task<SingleRateValueResolverResult> GetCalculatedAsync(
        IProviderRateValueResolver resolver,
        SingleExchangeRateQueryParams query,
        string pivotCurrency,
        CancellationToken ct);

    Task<MultiRateValueResolverResult> GetCalculatedAsync(
      IProviderRateValueResolver resolver,
      string pivotCurrency,
      MultiExchangeRateQueryParams query,
      IReadOnlyCollection<string> missingCodes,
      CancellationToken ct = default);
}
