using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public record ExchangeRatesAddedInfo(
int Inserted = 0,
int Skipped = 0
);
