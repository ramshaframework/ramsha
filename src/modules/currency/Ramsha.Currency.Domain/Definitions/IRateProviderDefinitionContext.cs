using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface IRateProviderDefinitionContext
{
    Dictionary<string, RateProviderDefinition> AllProviders { get; }
    void Providers(params RateProviderDefinition[] definitions);
    void Provide(RateProviderDefinition definition);
    RateProviderDefinitionBuilder Provide(string code, RateProviderKind kind = RateProviderKind.Other);
    RateProviderDefinition? GetProvide(string name);
}
