using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;


public static class CurrencyCodes
{
    public const string USD = nameof(USD);
    public const string EUR = nameof(EUR);
    public const string SAR = nameof(SAR);
    public const string YER = nameof(YER);
    public const string TST = nameof(TST);
}


public class DefaultCurrencyDefinition : ICurrencyDefiner
{
    public void Define(ICurrencyDefinitionContext context)
    {
        context
        .Currency(CurrencyCodes.USD)
        .WithDisplayName("USD Currency");

        context
        .Currency(CurrencyCodes.EUR)
        .WithDisplayName("EUR Currency");

        context
        .Currency(CurrencyCodes.SAR)
        .WithDisplayName("SAR Currency");

        context
        .Currency(CurrencyCodes.YER)
        .WithDisplayName("YER Currency")
        .WithDecimalPlaces(6);

        context
        .Currency(CurrencyCodes.TST)
        .WithDisplayName("TST Currency")
        .WithProviders(["M"]);
    }
}


public static class RateProviderCodes
{
    public const string M = nameof(M);
    public const string MNL = nameof(MNL);
    public const string YER_BANK = nameof(YER_BANK);
}


public class DefaultRateProviderDefinition : IRateProviderDefiner
{
    public void Define(IRateProviderDefinitionContext context)
    {
        context
        .Provide(RateProviderCodes.MNL)
        .WithDisplayName("Manual Rate Provider");

        context
        .Provide(RateProviderCodes.YER_BANK, RateProviderKind.CentralBank)
        .IsFetchInterval(TimeSpan.FromMinutes(2))
        .WithDisplayName("Yemen Bank Rate Provider");

        context
        .Provide(RateProviderCodes.M)
        .WithDisplayName("Memory Rate Provider")
        .IsFetchInterval(TimeSpan.FromMinutes(2));

    }
}
