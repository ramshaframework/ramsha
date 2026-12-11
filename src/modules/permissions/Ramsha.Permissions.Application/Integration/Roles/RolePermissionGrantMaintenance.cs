using Ramsha.Permissions.Shared;
using Microsoft.Extensions.Logging;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.UnitOfWork.Abstractions;
namespace Ramsha.Permissions.Application;
public sealed class RolePermissionGrantMaintenance(IPermissionRepository grants, IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions, IPermissionBatchPreloader preloader, IPermissionEvaluationCacheInvalidator evaluation,
    IPermissionAuditWriter audit, ILogger<RolePermissionGrantMaintenance> logger) : IRolePermissionGrantMaintenance
{
    public async Task<bool> HasRoleNameGrantsAsync(string roleName, CancellationToken cancellationToken = default)
    {
        using var unit = work.Begin(new());
        return (await ReadRoleRows(roleName, false, cancellationToken)).Count > 0;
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
            var rows = await ReadRoleRows(name, true, ct);
            var existing = replacement is null ? new HashSet<(string, string?, string)>()
                : (await ReadRoleRows(replacement, false, ct)).Select(p => (p.ProviderName, p.ProviderKey, p.Name)).ToHashSet();
            foreach (var row in rows)
            {
                var newKey = replacement is null ? null : RenameKey(row.ProviderName, row.ProviderKey!, replacement);
                if (replacement is null || !existing.Add((row.ProviderName, newKey, row.Name))) await grants.DeleteAsync(row, cancellationToken: ct);
                else row.ProviderKey = newKey;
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
    private async Task<List<Permission>> ReadRoleRows(string name, bool tracking, CancellationToken ct)
    {
        var prefix = "role:" + name.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + name + "|company:";
        System.Linq.Expressions.Expression<Func<Permission, bool>> filter = p =>
            p.ProviderName == "R" && p.ProviderKey == name ||
            (p.ProviderName == "RC" || p.ProviderName == "RCB") && p.ProviderKey != null && p.ProviderKey.StartsWith(prefix);
        var rows = tracking ? await grants.GetListAsync(filter, cancellationToken: ct) : await grants.ReadOnlyListAsync(filter, cancellationToken: ct);
        return rows.Where(p => p.ProviderName == "R" ? p.ProviderKey == name
            : p.ProviderName == "RC" ? ScopedPermissionKey.TryParseRoleCompany(p.ProviderKey, out var rc, out _) && rc == name
            : ScopedPermissionKey.TryParseRoleCompanyBranch(p.ProviderKey, out var rcb, out _, out _) && rcb == name).ToList();
    }
    private static string RenameKey(string provider, string key, string name)
    {
        if (provider == "RC" && ScopedPermissionKey.TryParseRoleCompany(key, out _, out var company)) return ScopedPermissionKey.BuildRoleCompany(name, company);
        if (provider == "RCB" && ScopedPermissionKey.TryParseRoleCompanyBranch(key, out _, out company, out var branch)) return ScopedPermissionKey.BuildRoleCompanyBranch(name, company, branch);
        return name;
    }
}
