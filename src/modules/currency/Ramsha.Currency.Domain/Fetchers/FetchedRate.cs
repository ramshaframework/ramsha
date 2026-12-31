using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public sealed record FetchedRate(
    string From,
    string To,
    decimal Rate,
    DateOnly EffectiveDate,
    RateType RateType);
