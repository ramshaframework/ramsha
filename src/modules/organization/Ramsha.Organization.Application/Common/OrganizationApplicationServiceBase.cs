using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Application;

/// <summary>
/// Base class for organization application services coordinating authorization, transactional UoWs, and invalidation.
/// </summary>
public abstract class OrganizationApplicationServiceBase(
    IOrganizationManagementAuthorizer authorizer,
    IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions,
    IEnumerable<IOrganizationChangeHandler>? changeHandlers = null)
{
    /// <summary>Authorizes <paramref name="permission"/> against the exact target company or branch scope.</summary>
    protected Task Authorize(string permission, CancellationToken ct, Guid? companyId = null, Guid? branchId = null)
        => authorizer.AuthorizeAsync(permission, companyId, branchId, ct);

    /// <summary>Executes a mutation inside a transaction and emits post-commit invalidation callbacks.</summary>
    protected async Task<T> Mutate<T>(Func<Task<T>> action, CancellationToken ct, Guid? userId = null, Guid? companyId = null)
    {
        // Join ambient UoW when transactional; do not pretend a child Complete commits it.
        // Otherwise own an independent transaction (also works for jobs/direct calls).
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        try
        {
            var result = await action();
            unit.OnCompleted(async () =>
            {
                foreach (var handler in changeHandlers ?? [])
                {
                    await handler.OnChangedAsync(userId, companyId, CancellationToken.None);
                }

                if (userId.HasValue)
                {
                    await revisions.BumpUserAsync(userId.Value, CancellationToken.None);
                }

                if (companyId.HasValue)
                {
                    await revisions.BumpCompanyAsync(companyId.Value, CancellationToken.None);
                }

                if (!userId.HasValue && !companyId.HasValue)
                {
                    await revisions.BumpGlobalAsync(CancellationToken.None);
                }
            });
            await unit.CompleteAsync(ct);
            return result;
        }
        catch
        {
            // A caller may catch the service exception and try to complete its
            // ambient unit. Never let partial membership changes be committed.
            if (!unit.IsCompleted)
            {
                await unit.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }

    /// <summary>Creates a 404 <see cref="RamshaErrorException"/>.</summary>
    // Preserve the protected customization hook; built-in call sites attach resource metadata.
    protected static RamshaErrorException Missing(string? what = null)
        => new((RamshaResultStatus)404, what is null ? null : what + " was not found.");

    /// <summary>Creates a 400 <see cref="RamshaErrorException"/>.</summary>
    protected static RamshaErrorException Invalid(string? message = null) => new((RamshaResultStatus)400, message);

    /// <summary>Creates a 409 <see cref="RamshaErrorException"/>.</summary>
    protected static RamshaErrorException Conflict(string? message = null) => new((RamshaResultStatus)409, message);
}
