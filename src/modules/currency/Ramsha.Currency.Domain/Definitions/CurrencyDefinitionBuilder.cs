using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;


public class CurrencyDefinitionBuilder
{
    private readonly CurrencyDefinition _currency;

    public CurrencyDefinitionBuilder(CurrencyDefinition currency)
    {
        _currency = currency;
    }

    public CurrencyDefinitionBuilder WithDisplayName(string displayName)
    {
        _currency.DisplayName = displayName;
        return this;
    }

    public CurrencyDefinitionBuilder WithSymbol(string symbol)
    {
        _currency.Symbol = symbol;
        return this;
    }

    public CurrencyDefinitionBuilder WithDecimalPlaces(int decimalPlaces)
    {
        _currency.DecimalPlaces = decimalPlaces;
        return this;
    }

    public CurrencyDefinitionBuilder WithProviders(string[] providers)
    {
        _currency.Providers = providers.ToList();
        return this;
    }

}
