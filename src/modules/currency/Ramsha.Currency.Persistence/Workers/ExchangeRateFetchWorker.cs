using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;
using Ramsha;
using Ramsha.EntityFrameworkCore;
using Ramsha.Currency.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Persistence;

public sealed class ExchangeRateFetchWorker(
    IServiceScopeFactory scopeFactory,
        ILogger<ExchangeRateFetchWorker> logger,
        IOptions<CurrencyOptions> options) : BackgroundService
{

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(options.Value.MinimumFetchInterval);

        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await RunDueProvidersAsync(ct);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Rate fetch cycle failed.");
            }
        }
    }

    private async Task RunDueProvidersAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        var providerRepo = scope.ServiceProvider
            .GetRequiredService<IRepository<ExchangeRateProvider, Guid>>();
        var fetcher = scope.ServiceProvider
            .GetRequiredService<IExchangeRateFetcher>();
        var logStore = scope.ServiceProvider
            .GetRequiredService<IRateFetchLogStore>();


        var due = await providerRepo.GetListAsync(
            criteria: p => p.IsActive && p.Method == RateProviderMethod.FetchInterval && p.FetchIntervalSeconds != 0, cancellationToken: ct);

        foreach (var provider in due)
        {
            var lastRun = await logStore.GetLastRunDate(provider.Code, ct);

            var interval = TimeSpan.FromSeconds(provider.FetchIntervalSeconds);
            var nextDue = (lastRun ?? DateTimeOffset.MinValue) + interval;
            if (DateTimeOffset.UtcNow < nextDue) continue;

            logger.LogInformation("Fetching provider {Code}", provider.Code);

            var result = await fetcher.FetchAsync(provider.Code, ct);
            if (!result.Succeeded)
                logger.LogWarning("Provider {Code} fetch returned {Msg}",
                    provider.Code, result.Error?.Message ?? result.Error?.Code);
        }
    }
}
