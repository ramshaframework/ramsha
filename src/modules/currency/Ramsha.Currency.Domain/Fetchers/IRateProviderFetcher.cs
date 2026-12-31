using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;


public interface IRateProviderFetcher
{
    string ProviderCode { get; }

    Task<IReadOnlyList<FetchedRate>> FetchAsync(CancellationToken ct = default);
}

public abstract class RateProviderFetcher(string providerCode) : IRateProviderFetcher
{
    public string ProviderCode => providerCode;
    public abstract Task<IReadOnlyList<FetchedRate>> FetchAsync(CancellationToken ct = default);

}
