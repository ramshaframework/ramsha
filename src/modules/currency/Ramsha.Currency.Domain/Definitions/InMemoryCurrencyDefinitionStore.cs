using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class InMemoryCurrencyDefinitionStore : ICurrencyDefinitionStore
{
    private readonly Lazy<Dictionary<string, CurrencyDefinition>> _lazyCurrencyDefinitions;
    private IDictionary<string, CurrencyDefinition> CurrencyDefinitions => _lazyCurrencyDefinitions.Value;
    private readonly IServiceProvider _serviceProvider;
    private readonly CurrencyOptions _options;

    public InMemoryCurrencyDefinitionStore(IServiceProvider serviceProvider
    , IOptions<CurrencyOptions> options)
    {
        _options = options.Value;
        _serviceProvider = serviceProvider;
        _lazyCurrencyDefinitions = new(CreateCurrencies, true);
    }

    private Dictionary<string, CurrencyDefinition> CreateCurrencies()
    {
        using var scope = _serviceProvider.CreateScope();
        var context = new CurrencyDefinitionContext();

        var definers = _options
        .CurrencyDefiners
        .Select(dp => scope.ServiceProvider.GetRequiredService(dp) as ICurrencyDefiner)
        .ToList();

        foreach (var definer in definers)
            definer?.Define(context);

        return context.AllCurrencies;
    }
    public async Task<CurrencyDefinition?> FindAsync(string code)
    {
        return CurrencyDefinitions.TryGetValue(code, out var def) ? def : null;
    }

    public Task<IReadOnlyList<CurrencyDefinition>> GetAllAsync()
    {
        return Task.FromResult<IReadOnlyList<CurrencyDefinition>>(CurrencyDefinitions.Values.ToImmutableArray());
    }
}
