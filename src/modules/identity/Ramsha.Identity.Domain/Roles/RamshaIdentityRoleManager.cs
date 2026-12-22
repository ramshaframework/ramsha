using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Ramsha.Identity.Contracts;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Identity.Domain;

/// <summary>Convenience <see cref="RoleManager{TRole}"/> specialization for <see cref="Guid"/> keys.</summary>
public class RamshaIdentityRoleManager<TRole>(
    IRoleStore<TRole> store,
    IEnumerable<IRoleValidator<TRole>> roleValidators,
    ILookupNormalizer keyNormalizer,
    IdentityErrorDescriber errors,
    ILogger<RamshaIdentityRoleManager<TRole>> logger,
    IEnumerable<IIdentityRoleDeletionHandler<Guid>>? deletionHandlers = null,
    IUnitOfWorkManager? work = null)
    : RamshaIdentityRoleManager<TRole, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>>(
        store,
        roleValidators,
        keyNormalizer,
        errors,
        logger,
        deletionHandlers,
        work)
    where TRole : RamshaIdentityRole, new()
{
}

/// <summary>
/// <see cref="RoleManager{TRole}"/> enforcing system-role protection and atomic transactional deletion handlers.
/// </summary>
public class RamshaIdentityRoleManager<TRole, TId, TUserRole, TRoleClaim> : RoleManager<TRole>
    where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>, new()
    where TId : IEquatable<TId>
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
{
    private readonly IReadOnlyList<IIdentityRoleDeletionHandler<TId>> _deletionHandlers;
    private readonly IUnitOfWorkManager? _work;

    /// <summary>Initializes a new role manager instance.</summary>
    public RamshaIdentityRoleManager(
        IRoleStore<TRole> store,
        IEnumerable<IRoleValidator<TRole>> roleValidators,
        ILookupNormalizer keyNormalizer,
        IdentityErrorDescriber errors,
        ILogger<RamshaIdentityRoleManager<TRole, TId, TUserRole, TRoleClaim>> logger,
        IEnumerable<IIdentityRoleDeletionHandler<TId>>? deletionHandlers = null,
        IUnitOfWorkManager? work = null)
        : base(
            store,
            roleValidators,
            keyNormalizer,
            errors,
            logger)
    {
        _deletionHandlers = deletionHandlers?.ToArray() ?? [];
        _work = work;
    }

    /// <inheritdoc />
    public override Task<IdentityResult> SetRoleNameAsync(TRole role, string? name)
    {
        ArgumentNullException.ThrowIfNull(role);
        if (role.IsSystem && !string.Equals(role.Name, name, StringComparison.Ordinal))
        {
            return Task.FromResult(SystemRoleError());
        }

        return base.SetRoleNameAsync(role, name);
    }

    private static IdentityResult SystemRoleError() => IdentityResult.Failed(new IdentityError
    {
        Code = "Identity:Roles:SystemRoleProtected",
        Description = "A system role cannot be renamed or deleted."
    });

    /// <inheritdoc />
    public override async Task<IdentityResult> DeleteAsync(TRole role)
    {
        ArgumentNullException.ThrowIfNull(role);
        if (role.IsSystem)
        {
            return SystemRoleError();
        }

        if (_deletionHandlers.Count == 0)
        {
            return await base.DeleteAsync(role);
        }

        var work = _work ?? throw new InvalidOperationException("Role deletion handlers require a unit of work manager.");
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        try
        {
            // A shared UoW alone is not an atomic transaction across independent databases.
            // Validate existing enlistments and guard every later handler enlistment/commit.
            unit.RequireAtomicTransaction();
            var result = await base.DeleteAsync(role);
            if (!result.Succeeded)
            {
                await unit.RollbackAsync();
                return result;
            }

            foreach (var handler in _deletionHandlers)
            {
                await handler.OnDeletingAsync(role.Id, CancellationToken);
            }

            await unit.CompleteAsync();
            return result;
        }
        catch
        {
            if (!unit.IsCompleted)
            {
                await unit.RollbackAsync();
            }

            throw;
        }
    }
}
