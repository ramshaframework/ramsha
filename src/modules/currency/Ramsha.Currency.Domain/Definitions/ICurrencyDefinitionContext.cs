using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface ICurrencyDefinitionContext
{
    Dictionary<string, CurrencyDefinition> AllCurrencies { get; }
    void Currencies(params CurrencyDefinition[] definitions);
    void Currency(CurrencyDefinition definition);
    CurrencyDefinitionBuilder Currency(string code);
    CurrencyDefinition? GetCurrency(string name);
}
