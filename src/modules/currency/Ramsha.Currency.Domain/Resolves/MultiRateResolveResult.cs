using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public record MultiRateResolveResult(IEnumerable<decimal> Rates, bool IsSuccess, string? Error);
