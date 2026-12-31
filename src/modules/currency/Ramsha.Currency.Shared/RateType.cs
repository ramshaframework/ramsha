using Ramsha;

namespace Ramsha.Currency.Shared;

public enum RateType
{
    Spot = 1, // daily rate
    PeriodEnd = 2,
    Average = 3,
    Historical = 4
}
