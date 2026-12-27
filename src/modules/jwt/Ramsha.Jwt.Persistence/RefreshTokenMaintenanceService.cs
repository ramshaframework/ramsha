using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.Jwt.Domain;

namespace Ramsha.Jwt.Persistence;

/// <summary>Periodically hashes legacy refresh tokens and removes expired or revoked rows after retention.</summary>
public sealed class RefreshTokenMaintenanceService(
    IServiceScopeFactory scopes,
    IOptions<RefreshTokenMaintenanceOptions> options,
    ILogger<RefreshTokenMaintenanceService> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        settings.Validate();
        if (!settings.Enabled) return;

        if (settings.RunOnStartup) await RunOnceAsync(stoppingToken);
        using var timer = new PeriodicTimer(settings.Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken)) await RunOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    /// <summary>Runs migration and cleanup in bounded repository batches until no more rows are eligible.</summary>
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        settings.Validate();
        if (!settings.Enabled) return;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var migrated = 0;
            int changed;
            do
            {
                changed = await repository.UpgradeLegacyTokensAsync(settings.BatchSize, cancellationToken);
                migrated += changed;
            } while (changed == settings.BatchSize);

            var cutoff = DateTime.UtcNow - settings.Retention;
            var removed = 0;
            do
            {
                changed = await repository.CleanupAsync(cutoff, settings.BatchSize, cancellationToken);
                removed += changed;
            } while (changed == settings.BatchSize);

            if (migrated > 0 || removed > 0)
            {
                logger.LogInformation("JWT refresh-token maintenance migrated {Migrated} legacy tokens and removed {Removed} expired or revoked tokens.", migrated, removed);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            // Do not log exception messages or SQL parameters: they can contain bearer tokens.
            logger.LogError("JWT refresh-token maintenance failed ({ErrorType}).", error.GetType().Name);
        }
    }
}
