using Ramsha;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Contracts
{
    public record RateProviderDto(
         string Code,
         string DisplayName,
         RateProviderKind Kind,
         RateProviderMethod Method
    );


    public record AddExchangeRateInput(
     string Provider,
     string From,
     string To,
     decimal Rate,
     DateOnly EffectiveDate,
     RateType RateType,
     string? Notes
    );


    public record SingleRateValueDto(string BaseCurrency,
     string TargetCurrency, decimal? Rate);
    public record MultiRateValueDto(string BaseCurrency,
     string[] TargetCurrencies, IReadOnlyDictionary<string, decimal> Rates);

    public record ExchangeRateDto(
     Guid Id,
     string From,
     string To,
     decimal Rate,
     DateOnly EffectiveDate,
     RateType RateType,
     string Provider,
     string? Notes
    );
}
