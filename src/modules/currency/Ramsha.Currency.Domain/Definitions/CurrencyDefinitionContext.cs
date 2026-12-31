using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;


public class CurrencyDefinitionContext : ICurrencyDefinitionContext
{
    private readonly Dictionary<string, CurrencyDefinition> _rootSettingDefinitions = new();


    public void Currencies(params CurrencyDefinition[] definitions)
    {
        foreach (var definition in definitions)
        {
            _rootSettingDefinitions[definition.Code] = definition;
        }
    }


    public void Currency(CurrencyDefinition definition)
    {
        _rootSettingDefinitions[definition.Code] = definition;
    }

    public CurrencyDefinitionBuilder Currency(string code)
    {
        var setting = CurrencyDefinition.Create(code);
        _rootSettingDefinitions[setting.Code] = setting;
        return new CurrencyDefinitionBuilder(setting);
    }

    public CurrencyDefinition? GetCurrency(string name)
    => _rootSettingDefinitions.TryGetValue(name, out var def) ? def : null;


    public Dictionary<string, CurrencyDefinition> AllCurrencies => _rootSettingDefinitions;
}
