using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class InMemoryRateProviderDefinitionStore : IRateProviderDefinitionStore
{
    private readonly Lazy<Dictionary<string, RateProviderDefinition>> _lazyRateProviderDefinitions;
    private IDictionary<string, RateProviderDefinition> RateProviderDefinitions => _lazyRateProviderDefinitions.Value;
    private readonly IServiceProvider _serviceProvider;
    private readonly CurrencyOptions _options;

    public InMemoryRateProviderDefinitionStore(IServiceProvider serviceProvider
    , IOptions<CurrencyOptions> options)
    {
        _options = options.Value;
        _serviceProvider = serviceProvider;
        _lazyRateProviderDefinitions = new(CreateProviders, true);
    }

    private Dictionary<string, RateProviderDefinition> CreateProviders()
    {
        using var scope = _serviceProvider.CreateScope();
        var context = new RateProviderDefinitionContext();

        var definers = _options
        .RateProviderDefiners
        .Select(dp => scope.ServiceProvider.GetRequiredService(dp) as IRateProviderDefiner)
        .ToList();

        foreach (var definer in definers)
            definer?.Define(context);

        return context.AllProviders;
    }
    public async Task<RateProviderDefinition?> FindAsync(string code)
    {
        return RateProviderDefinitions.TryGetValue(code, out var def) ? def : null;
    }

    public Task<IReadOnlyList<RateProviderDefinition>> GetAllAsync()
    {
        return Task.FromResult<IReadOnlyList<RateProviderDefinition>>(RateProviderDefinitions.Values.ToImmutableArray());
    }
}
