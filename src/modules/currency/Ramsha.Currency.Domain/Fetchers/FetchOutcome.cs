using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public enum FetchOutcome
{
    Unknown = 0,
    Pending = 1,
    Success = 2,
    Failed = 3,
    NoChanges = 4,
    Partial = 5,
    Cancelled = 6

}
