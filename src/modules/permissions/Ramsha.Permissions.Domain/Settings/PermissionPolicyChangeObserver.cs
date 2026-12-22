using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Settings;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Invalidates permission caches, bumps the global revision, and writes audit records when policy settings commit.
/// </summary>
public sealed class PermissionPolicyChangeObserver(
    IServiceProvider services,
    IOptions<PermissionPolicyOptions> limits,
    ILogger<PermissionPolicyChangeObserver> logger) : ISettingChangeObserver
{
    /// <inheritdoc />
    public async Task OnCommittedAsync(SettingChange change)
    {
        if (!PermissionSettingNames.Defaults(limits.Value).ContainsKey(change.Name))
        {
            return;
        }

        services.GetService<IPermissionBatchPreloader>()?.Clear();
        services.GetService<IPermissionEvaluationCacheInvalidator>()?.Clear();
        try
        {
            if (services.GetService<IPermissionRevisionInvalidator>() is { } revisions)
            {
                await revisions.BumpGlobalAsync();
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Permission policy committed, but revision invalidation failed.");
        }

        if (services.GetService<IPermissionAuditWriter>() is { } audit)
        {
            await audit.RecordAsync(new(
                change.IsReset ? "Permission.Policy.Reset" : "Permission.Policy.Set",
                change.ProviderName,
                change.ProviderKey,
                null,
                null,
                null,
                null,
                null,
                new { SettingName = change.Name, change.ValueJson, RestoresDefault = change.IsReset },
                true));
        }
        // The request's policy snapshot deliberately remains pinned. The next scope reads new settings.
    }
}
