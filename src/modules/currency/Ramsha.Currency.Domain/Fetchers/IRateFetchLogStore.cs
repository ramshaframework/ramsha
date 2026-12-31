using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface IRateFetchLogStore
{
    Task AddAsync(FetchLogInfo logInfo, CancellationToken ct = default);
    Task<DateTime?> GetLastRunDate(string provider, CancellationToken ct = default);
}
