using Microsoft.Extensions.DependencyInjection;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.Security.Users;
using Ramsha.UnitOfWork.Abstractions;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha.Common.Application;

/// <summary>
/// Base class for Ramsha application services exposing unit-of-work helpers, mediator dispatch,
/// current user access, and typed result factory methods.
/// </summary>
public abstract class RamshaService
{
    /// <summary>Gets or sets the property-injected service provider.</summary>
    [Injectable]
    public IServiceProvider ServiceProvider { get; set; } = default!;

    /// <summary>Gets the <see cref="IUnitOfWorkManager"/>.</summary>
    protected IUnitOfWorkManager UnitOfWorkManager => ServiceProvider.GetLazyService<IUnitOfWorkManager>().Value;

    /// <summary>Gets the <see cref="IRamshaMediator"/> for sending commands and queries.</summary>
    protected IRamshaMediator Mediator => ServiceProvider.GetLazyService<IRamshaMediator>().Value;

    /// <summary>Gets the current authenticated user accessor.</summary>
    protected ICurrentUser CurrentUser => ServiceProvider.GetLazyService<ICurrentUser>().Value;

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

    /// <summary>Executes <paramref name="action"/> inside a reserved or newly created unit of work.</summary>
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

    /// <summary>Executes <paramref name="action"/> inside a reserved or newly created unit of work.</summary>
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

    /// <summary>Gets a shared no-content success result.</summary>
    protected NoContentResult NoContent => RamshaResults.NoContent;

    /// <summary>Creates an empty success result.</summary>
    protected SuccessResult Success() => RamshaResults.Success();

    /// <summary>Creates a success result carrying <paramref name="value"/>.</summary>
    protected SuccessResult<TValue> Success<TValue>(TValue value) => RamshaResults.Success(value);

    /// <summary>Creates an accepted background-job result.</summary>
    protected AcceptedResult Accepted(JobInfo job) => RamshaResults.Accepted(job);

    /// <summary>Creates a default not-found error result.</summary>
    protected NotFoundError NotFound() => RamshaResults.NotFound();

    /// <summary>Creates a parameterized not-found error result.</summary>
    protected NotFoundError NotFound(string code = NOT_FOUND, string? message = null, IEnumerable<NamedError>? errors = null, params object?[] arguments)
        => RamshaResults.NotFound(code, message, errors, arguments);

    /// <summary>Creates a default validation error result.</summary>
    protected InvalidError Invalid() => RamshaResults.Invalid();

    /// <summary>Creates a parameterized validation error result.</summary>
    protected InvalidError Invalid(string code = INVALID, string? message = null, IEnumerable<NamedError>? errors = null, params object?[] arguments)
        => RamshaResults.Invalid(code, message, errors, arguments);

    /// <summary>Creates a default unauthenticated error result.</summary>
    protected UnauthenticatedError Unauthenticated() => RamshaResults.Unauthenticated();

    /// <summary>Creates a parameterized unauthenticated error result.</summary>
    protected UnauthenticatedError Unauthenticated(string code = UNAUTHENTICATED, string? message = null, IEnumerable<NamedError>? errors = null, params object?[] arguments)
        => RamshaResults.Unauthenticated(code, message, errors, arguments);

    /// <summary>Creates a default forbidden error result.</summary>
    protected ForbiddenError Forbidden() => RamshaResults.Forbidden();

    /// <summary>Creates a parameterized forbidden error result.</summary>
    protected ForbiddenError Forbidden(string code = FORBIDDEN, string? message = null, IEnumerable<NamedError>? errors = null, params object?[] arguments)
        => RamshaResults.Forbidden(code, message, errors, arguments);

    /// <summary>Creates a default internal server error result.</summary>
    protected InternalError InternalError() => RamshaResults.InternalError();

    /// <summary>Creates a parameterized internal server error result.</summary>
    protected InternalError InternalError(string code = INTERNAL_ERROR, string? message = null, IEnumerable<NamedError>? errors = null, params object?[] arguments)
        => RamshaResults.InternalError(code, message, errors, arguments);
}
