using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public sealed record MultiRateValueResolverResult(
RateValueResolverStatus Status,
IReadOnlyDictionary<string, decimal?>? Rates = null,
string? Error = null);
