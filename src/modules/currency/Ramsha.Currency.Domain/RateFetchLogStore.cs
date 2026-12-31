using Ramsha.Common.Domain;
using Ramsha;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class RateFetchLogStore(
IRepository<RateFetchLog> repository
) : IRateFetchLogStore
{

    public async Task<DateTime?> GetLastRunDate(string provider, CancellationToken ct = default)
    {
        var log = await repository.ReadOnlyAsync(
               specBuilder: query =>
               {
                   query
                   .Where(l => l.Provider == provider)
                   .OrderByDescending(l => l.StartedAt);
               }, ct);

        return log?.StartedAt;
    }
    public async Task AddAsync(FetchLogInfo logInfo, CancellationToken ct = default)
    {
        var log = RateFetchLog.FromLogInfo(logInfo);
        await repository.AddAsync(log);
    }
}
