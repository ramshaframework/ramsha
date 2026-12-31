using Ramsha;

namespace Ramsha.Currency.Shared;

public record SingleExchangeRateQueryParams(string From, string To, DateOnly? OnDate = null, RateType RateType = RateType.Spot);
