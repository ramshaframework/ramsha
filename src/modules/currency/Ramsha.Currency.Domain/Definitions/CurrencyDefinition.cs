using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;


public class CurrencyDefinition
{
    public string Code { get; private set; }
    public string DisplayName { get; internal set; }
    public string? Symbol { get; internal set; }
    public int DecimalPlaces { get; internal set; } = 2;
    public List<string> Providers { get; internal set; } = [];

    internal CurrencyDefinition(string code)
    {
        Code = code;
        DisplayName = code;
    }

    public static CurrencyDefinition Create(string code)
        => new CurrencyDefinition(code);

}
