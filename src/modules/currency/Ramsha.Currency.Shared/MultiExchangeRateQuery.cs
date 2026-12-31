using Ramsha;

namespace Ramsha.Currency.Shared;

public record MultiExchangeRateQueryParams(string From, string[] To, DateOnly? OnDate = null, RateType RateType = RateType.Spot);
