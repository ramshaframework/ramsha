using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Domain;

/// <summary>
/// Explicit trusted bootstrap API; never runs automatically or creates users/secrets.
/// </summary>
public class GlobalOrganizationAccessSeeder(
    IRepository<GlobalOrganizationAccess> repository,
    IUserFinder<Guid> users,
    IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions,
    IEnumerable<IOrganizationChangeHandler>? changeHandlers = null) : IGlobalOrganizationAccessSeeder
{
    /// <inheritdoc />
    public async Task<bool> EnsureGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        try
        {
            // The Identity directory also needs an enlisted context. Start the UoW
            // before checking it, so installation tooling can call this API directly.
            if (!await users.ExistsAsync(userId, cancellationToken))
            {
                return false;
            }

            if (await repository.AnyAsync(x => x.UserId == userId, cancellationToken))
            {
                return false;
            }

            await repository.AddAsync(new GlobalOrganizationAccess(userId), cancellationToken: cancellationToken);
            unit.OnCompleted(async () =>
            {
                foreach (var handler in changeHandlers ?? [])
                {
                    await handler.OnChangedAsync(userId, null, CancellationToken.None);
                }

                await revisions.BumpUserAsync(userId, CancellationToken.None);
            });
            await unit.CompleteAsync(cancellationToken);
            return true;
        }
        catch
        {
            if (!unit.IsCompleted)
            {
                await unit.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }
}
