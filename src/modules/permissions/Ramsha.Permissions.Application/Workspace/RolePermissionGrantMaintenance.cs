using Microsoft.Extensions.Logging;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.UnitOfWork.Abstractions;
namespace Ramsha.Permissions.Application;
public sealed class RolePermissionGrantMaintenance(IPermissionRepository grants, IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions, IPermissionBatchPreloader preloader, IPermissionEvaluationCacheInvalidator evaluation,
    IPermissionAuditService audit, ILogger<RolePermissionGrantMaintenance> logger) : IRolePermissionGrantMaintenance
{
    public async Task<bool> HasRoleNameGrantsAsync(string roleName, CancellationToken cancellationToken = default)
    {
        using var unit = work.Begin(new());
        return await grants.AnyAsync(p => p.ProviderName == "R" && p.ProviderKey == roleName, cancellationToken);
    }
    public Task<int> RenameRoleGrantsAsync(string oldRoleName, string newRoleName, CancellationToken cancellationToken = default)
        => Mutate(oldRoleName, newRoleName, cancellationToken);
    public Task<int> DeleteRoleGrantsAsync(string roleName, CancellationToken cancellationToken = default) => Mutate(roleName, null, cancellationToken);
    private async Task<int> Mutate(string name, string? replacement, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (replacement is not null) ArgumentException.ThrowIfNullOrWhiteSpace(replacement);
        if (name == replacement) return 0;
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        try
        {
            var rows = await grants.GetListAsync(p => p.ProviderName == "R" && p.ProviderKey == name, cancellationToken: ct);
            var existing = replacement is null ? new HashSet<string>() : (await grants.ReadOnlyListAsync(p => p.ProviderName == "R" && p.ProviderKey == replacement, cancellationToken: ct)).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                if (replacement is null || !existing.Add(row.Name)) await grants.DeleteAsync(row, cancellationToken: ct);
                else row.ProviderKey = replacement;
            }
            unit.OnCompleted(async () =>
            {
                preloader.Clear(); evaluation.Clear();
                try { await revisions.BumpGlobalAsync(CancellationToken.None); }
                catch (Exception ex) { logger.LogError(ex, "Role grant maintenance committed, but revision invalidation failed."); }
                await audit.RecordAsync(new(replacement is null ? "Role.DeleteGrants" : "Role.RenameGrants", "R", name, null, null, name, null, null, new { NewName = replacement }, true), CancellationToken.None);
            });
            await unit.CompleteAsync(ct); return rows.Count;
        }
        catch { if (!unit.IsCompleted) await unit.RollbackAsync(CancellationToken.None); throw; }
    }
}
