using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Base MVC controller with view support exposing Ramsha unit-of-work and global query filter helpers.
/// </summary>
[Route("[controller]")]
public class RamshaController : Controller
{
    /// <summary>Gets the active <see cref="IUnitOfWorkManager"/> from request services.</summary>
    protected IUnitOfWorkManager UnitOfWorkManager => HttpContext.RequestServices.GetLazyRequiredService<IUnitOfWorkManager>().Value;

    /// <summary>Gets the active <see cref="IGlobalQueryFilterManager"/> from request services.</summary>
    protected IGlobalQueryFilterManager GlobalQueryFilterManager => HttpContext.RequestServices.GetLazyRequiredService<IGlobalQueryFilterManager>().Value;

    /// <summary>Executes <paramref name="action"/> inside a transactional unit of work.</summary>
    protected Task<T> TransactionalUnitOfWork<T>(Func<Task<T>> action)
    {
        return UnitOfWork(action, true);
    }

    /// <summary>Executes <paramref name="action"/> inside a transactional unit of work.</summary>
    protected Task TransactionalUnitOfWork(Func<Task> action)
    {
        return UnitOfWork(action, true);
    }

    /// <summary>
    /// Executes <paramref name="action"/> inside a reserved or newly created unit of work.
    /// </summary>
    protected async Task<T> UnitOfWork<T>(Func<Task<T>> action, bool isTransactional = false)
    {
        var options = new UnitOfWorkOptions
        {
            IsTransactional = isTransactional
        };

        if (UnitOfWorkManager.TryBeginReserved(
                RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName,
                options))
        {
            var result = await action();
            if (UnitOfWorkManager.Current is not null)
            {
                await UnitOfWorkManager.Current.SaveChangesAsync();
            }

            return result;
        }

        using var uow = UnitOfWorkManager.Begin(options);
        var value = await action();
        await uow.CompleteAsync();
        return value;
    }

    /// <summary>
    /// Executes <paramref name="action"/> inside a reserved or newly created unit of work.
    /// </summary>
    protected async Task UnitOfWork(Func<Task> action, bool isTransactional = false)
    {
        var options = new UnitOfWorkOptions
        {
            IsTransactional = isTransactional
        };

        if (UnitOfWorkManager.TryBeginReserved(
                RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName,
                options))
        {
            await action();
            if (UnitOfWorkManager.Current is not null)
            {
                await UnitOfWorkManager.Current.SaveChangesAsync();
            }

            return;
        }

        using var uow = UnitOfWorkManager.Begin(options);
        await action();
        await uow.CompleteAsync();
    }
}
