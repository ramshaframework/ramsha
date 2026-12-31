using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public sealed record SingleRateValueResolverResult(
    RateValueResolverStatus Status,
    decimal? Rate = null,
    string? Error = null);
