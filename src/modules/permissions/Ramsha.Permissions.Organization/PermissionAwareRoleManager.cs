using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Ramsha.Common.Domain;
using Ramsha.Identity.Domain;
using Ramsha.Organization.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.UnitOfWork.Abstractions;
namespace Ramsha.Permissions.Organization;
public sealed class PermissionAwareRoleManager<TRole, TUserRole, TRoleClaim>(IRoleStore<TRole> store,
    IEnumerable<IRoleValidator<TRole>> validators, ILookupNormalizer normalizer, IdentityErrorDescriber errors,
    ILogger<RamshaIdentityRoleManager<TRole, Guid, TUserRole, TRoleClaim>> logger,
    IIdentityRoleRepository<TRole, Guid> roles, IRepository<OrganizationRoleAssignment> assignments,
    IRolePermissionGrantMaintenance maintenance, IUnitOfWorkManager work)
    : RamshaIdentityRoleManager<TRole, Guid, TUserRole, TRoleClaim>(store, validators, normalizer, errors, logger)
    where TRole : RamshaIdentityRole<Guid, TUserRole, TRoleClaim>, new()
    where TUserRole : RamshaIdentityUserRole<Guid>, new() where TRoleClaim : RamshaIdentityRoleClaim<Guid>, new()
{
    public override async Task<IdentityResult> CreateAsync(TRole role)
    {
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        try
        {
            if (await maintenance.HasRoleNameGrantsAsync(role.Name)) return IdentityResult.Failed(new IdentityError { Code = "OrphanRoleGrants", Description = "Clean up existing exact-name grants before reusing this role name." });
            var result = await base.CreateAsync(role);
            if (result.Succeeded) await unit.CompleteAsync(); else await unit.RollbackAsync();
            return result;
        }
        catch { if (!unit.IsCompleted) await unit.RollbackAsync(); throw; }
    }
    public override async Task<IdentityResult> UpdateAsync(TRole role)
    {
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        try
        {
            var old = await roles.ReadOnlyAsync(x => x.Id == role.Id);
            if (old is null) return IdentityResult.Failed(new IdentityError { Code = "RoleNotFound" });
            var tracked = await roles.FindAsync(x => x.Id == role.Id) ?? throw new InvalidOperationException("Role was removed.");
            // Copy scalar application fields too when the caller loaded the role in
            // an outer, non-transactional context. Do not copy navigation collections.
            if (!ReferenceEquals(tracked, role))
                foreach (var property in typeof(TRole).GetProperties().Where(p => p.CanRead && p.SetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0 &&
                    (p.PropertyType.IsValueType || p.PropertyType == typeof(string) || p.PropertyType == typeof(byte[]))))
                    property.SetValue(tracked, property.GetValue(role));
            var result = await base.UpdateAsync(tracked);
            if (!result.Succeeded) { await unit.RollbackAsync(); return result; }
            if (!string.Equals(old.Name, tracked.Name, StringComparison.Ordinal)) await maintenance.RenameRoleGrantsAsync(old.Name, tracked.Name);
            await unit.CompleteAsync(); return result;
        }
        catch { if (!unit.IsCompleted) await unit.RollbackAsync(); throw; }
    }
    public override async Task<IdentityResult> DeleteAsync(TRole role)
    {
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        try
        {
            var tracked = await roles.FindAsync(x => x.Id == role.Id);
            if (tracked is null) return IdentityResult.Failed(new IdentityError { Code = "RoleNotFound" });
            var name = tracked.Name;
            var result = await base.DeleteAsync(tracked);
            if (!result.Succeeded) { await unit.RollbackAsync(); return result; }
            await maintenance.DeleteRoleGrantsAsync(name);
            await assignments.DeleteRangeAsync(await assignments.GetListAsync(x => x.RoleId == role.Id));
            await unit.CompleteAsync(); return result;
        }
        catch { if (!unit.IsCompleted) await unit.RollbackAsync(); throw; }
    }
}
