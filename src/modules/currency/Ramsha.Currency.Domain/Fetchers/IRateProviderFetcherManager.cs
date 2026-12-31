using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface IRateProviderFetcherManager
{
    IReadOnlyList<IRateProviderFetcher> Fetchers { get; }
}


public class RateProviderFetcherManager : IRateProviderFetcherManager
{
    public IReadOnlyList<IRateProviderFetcher> Fetchers => _lazyFetchers.Value;
    private readonly Lazy<List<IRateProviderFetcher>> _lazyFetchers;

    public RateProviderFetcherManager(
        IServiceProvider serviceProvider,
        IOptions<CurrencyOptions> options)
    {
        Options = options.Value;
        ServiceProvider = serviceProvider;
        _lazyFetchers = new(GetFetchers, true);
    }

    protected CurrencyOptions Options { get; }
    protected IServiceProvider ServiceProvider { get; }

    protected virtual List<IRateProviderFetcher> GetFetchers()
    {
        var fetchers = Options
            .RateProviderFetchers
            .Select(type => (ServiceProvider.GetRequiredService(type) as IRateProviderFetcher)!)
            .ToList();

        var multipleFetchers = fetchers.GroupBy(p => p.ProviderCode).FirstOrDefault(x => x.Count() > 1);
        if (multipleFetchers != null)
        {
            throw new Exception($"Duplicate provider code detected");
        }

        return fetchers;
    }

}
