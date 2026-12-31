using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Domain;
using Ramsha.Currency.Shared;
using Ramsha.Currency.Contracts;
using Contracts = Ramsha.Currency.Contracts;

namespace Ramsha.Currency.Application;

public static class MapExtensions
{
    public static CurrencyDto ToDto(this Currency currency)
    => new CurrencyDto(
        currency.Id.Value,
        currency.DisplayName,
        currency.Symbol,
        currency.DecimalPlaces,
        currency.GetProviderList(),
        currency.Status,
        currency.IsFunctionalCandidate);

    public static ExchangeRateDto ToDto(this ExchangeRate rate)
    => new ExchangeRateDto(rate.Id,
    rate.From.Value,
    rate.To.Value,
    rate.Rate,
    rate.EffectiveDate,
    rate.RateType,
    rate.Provider,
    rate.Notes);


    public static RateProviderDto ToDto(this ExchangeRateProvider provider)
    => new RateProviderDto(provider.Code, provider.DisplayName, provider.Kind, provider.Method);

    public static BaseCurrencySettingDto ToDto(this BaseCurrencySetting s) => new(
      s.Id,
      s.OwnerId,
      s.Code.Value,
      s.EffectiveFromUtc,
      s.EffectiveToUtc,
      s.IsCurrent,
      s.Notes);
}
