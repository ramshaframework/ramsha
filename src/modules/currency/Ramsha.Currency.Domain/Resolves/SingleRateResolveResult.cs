using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public record SingleRateResolveResult(decimal? Rate, bool IsSuccess = false, string? Error = null);
