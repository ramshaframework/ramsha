using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class RateProviderDefinitionContext : IRateProviderDefinitionContext
{
    private readonly Dictionary<string, RateProviderDefinition> _rateProviderDefinitions = new();


    public void Providers(params RateProviderDefinition[] definitions)
    {
        foreach (var definition in definitions)
        {
            _rateProviderDefinitions[definition.Code] = definition;
        }
    }


    public void Provide(RateProviderDefinition definition)
    {
        _rateProviderDefinitions[definition.Code] = definition;
    }

    public RateProviderDefinitionBuilder Provide(string code, RateProviderKind kind = RateProviderKind.Other)
    {
        var provider = RateProviderDefinition.Create(code, kind);
        _rateProviderDefinitions[provider.Code] = provider;
        return new RateProviderDefinitionBuilder(provider);
    }

    public RateProviderDefinition? GetProvide(string name)
    => _rateProviderDefinitions.TryGetValue(name, out var def) ? def : null;


    public Dictionary<string, RateProviderDefinition> AllProviders => _rateProviderDefinitions;
}
