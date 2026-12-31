using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface IExchangeRateFetcher
{
    Task<IRamshaResult> FetchAsync(string provider, CancellationToken ct);
}
