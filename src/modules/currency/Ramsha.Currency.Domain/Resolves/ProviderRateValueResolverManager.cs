using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class ProviderRateValueResolverManager : IProviderRateValueResolverManager
{
    public IReadOnlyList<IProviderRateValueResolver> Resolvers => _lazyResolvers.Value;
    private readonly Lazy<List<IProviderRateValueResolver>> _lazyResolvers;

    public ProviderRateValueResolverManager(
        IServiceProvider serviceProvider,
        IOptions<CurrencyOptions> options)
    {
        Options = options.Value;
        ServiceProvider = serviceProvider;
        _lazyResolvers = new(GetResolvers, true);
    }

    protected CurrencyOptions Options { get; }
    protected IServiceProvider ServiceProvider { get; }

    protected virtual List<IProviderRateValueResolver> GetResolvers()
    {
        var fetchers = Options
            .RateValueResolvers
            .Select(type => (ServiceProvider.GetRequiredService(type) as IProviderRateValueResolver)!)
            .ToList();

        var multipleFetchers = fetchers.GroupBy(p => p.ProviderCode).FirstOrDefault(x => x.Count() > 1);
        if (multipleFetchers != null)
        {
            throw new Exception($"Duplicate Provider code detected for Rate Value Resolver");
        }

        return fetchers;
    }

}
