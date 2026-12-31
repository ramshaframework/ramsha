using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class RateProviderDefinitionBuilder
{
    private readonly RateProviderDefinition _provider;

    public RateProviderDefinitionBuilder(RateProviderDefinition provider)
    {
        _provider = provider;
    }

    public RateProviderDefinitionBuilder WithDisplayName(string displayName)
    {
        _provider.DisplayName = displayName;
        return this;
    }

    public RateProviderDefinitionBuilder IsFetchInterval(TimeSpan fetchInterval)
    {
        _provider.FetchInterval = fetchInterval;
        _provider.Method = RateProviderMethod.FetchInterval;
        return this;
    }
    public RateProviderDefinitionBuilder IsManual()
    {
        _provider.Method = RateProviderMethod.Manual;
        return this;
    }

    public RateProviderDefinitionBuilder SetKind(RateProviderKind kind)
    {
        _provider.Kind = kind;
        return this;
    }

}
