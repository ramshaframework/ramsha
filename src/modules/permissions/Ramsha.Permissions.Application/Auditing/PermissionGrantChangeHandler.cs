using Microsoft.Extensions.Logging;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Clears request-scoped caches, bumps snapshot revisions, and writes audit logs after permission grants commit.
/// </summary>
public sealed class PermissionGrantChangeHandler(
    IPermissionRevisionInvalidator revisions,
    IPermissionBatchPreloader preloader,
    IPermissionEvaluationCacheInvalidator evaluation,
    IPermissionAuditWriter audit,
    ILogger<PermissionGrantChangeHandler> logger) : IPermissionGrantChangeHandler
{
    /// <inheritdoc />
    public async Task OnCommittedAsync(PermissionGrantChange change, CancellationToken cancellationToken = default)
    {
        preloader.Clear();
        evaluation.Clear();
        var (user, role, company, branch) = Parse(change.ProviderName, change.ProviderKey);
        try
        {
            if (user.HasValue)
            {
                await revisions.BumpUserAsync(user.Value, cancellationToken);
            }

            if (company.HasValue)
            {
                await revisions.BumpCompanyAsync(company.Value, cancellationToken);
            }

            if (!user.HasValue && !company.HasValue)
            {
                await revisions.BumpGlobalAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Permission grants committed, but revision invalidation failed.");
        }

        await audit.RecordAsync(
            new("Permission.UpdateBatch", change.ProviderName, change.ProviderKey, user, null, role, company, branch, change.Changes, true),
            cancellationToken);
    }

    internal static (Guid? User, string? Role, Guid? Company, Guid? Branch) Parse(string provider, string key)
    {
        if (provider == "U" && ScopedPermissionKey.TryParseUser(key, out var user))
        {
            return (user, null, null, null);
        }

        if (provider == "R")
        {
            return (null, key, null, null);
        }

        if (provider == "UC" && ScopedPermissionKey.TryParseUserCompany(key, out user, out var company))
        {
            return (user, null, company, null);
        }

        if (provider == "UCB" && ScopedPermissionKey.TryParseUserCompanyBranch(key, out user, out company, out var branch))
        {
            return (user, null, company, branch);
        }

        if (provider == "RC" && ScopedPermissionKey.TryParseRoleCompany(key, out var role, out company))
        {
            return (null, role, company, null);
        }

        if (provider == "RCB" && ScopedPermissionKey.TryParseRoleCompanyBranch(key, out role, out company, out branch))
        {
            return (null, role, company, branch);
        }

        return (null, null, null, null);
    }
}
