using Ramsha;

namespace Ramsha.Currency.Shared;


public enum RateProviderKind
{
    CentralBank = 1,
    MarketData = 2,
    ExchangeRateApi = 3,
    Other = 4,
}

public enum RateProviderMethod
{
    Manual = 1,
    FetchInterval = 2,
}
