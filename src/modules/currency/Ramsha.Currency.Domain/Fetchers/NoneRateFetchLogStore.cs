using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class NoneRateFetchLogStore : IRateFetchLogStore
{
    public Task AddAsync(FetchLogInfo logInfo, CancellationToken ct = default)
    {
        return Task.CompletedTask;
    }

    public Task<DateTime?> GetLastRunDate(string provider, CancellationToken ct = default)
    {
        return Task.FromResult<DateTime?>(null);
    }
}
