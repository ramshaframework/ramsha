using Microsoft.Extensions.DependencyInjection;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.UnitOfWork.Abstractions;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Base class for command handlers returning <typeparamref name="TResult"/>, with built-in unit-of-work helpers.
/// </summary>
/// <typeparam name="TCommand">The command type handled by this instance.</typeparam>
/// <typeparam name="TResult">The result type returned by the handler.</typeparam>
public abstract class RamshaCommandHandler<TCommand, TResult> : IRamshaCommandHandler<TCommand, TResult>
    where TCommand : IRamshaCommand<TResult>
{
    /// <summary>
    /// Gets or sets the property-injected service provider used to lazily resolve framework services.
    /// </summary>
    [Injectable]
    public IServiceProvider ServiceProvider { get; set; } = default!;

    /// <summary>
    /// Gets the lazily resolved <see cref="IUnitOfWorkManager"/>.
    /// </summary>
    protected IUnitOfWorkManager UnitOfWorkManager => ServiceProvider.GetLazyRequiredService<IUnitOfWorkManager>().Value;

    /// <summary>
    /// Executes <paramref name="action"/> inside a transactional unit of work and returns its result.
    /// </summary>
    /// <typeparam name="T">The return type of the asynchronous action.</typeparam>
    /// <param name="action">The asynchronous operation to execute.</param>
    /// <returns>The value returned by <paramref name="action"/>.</returns>
    protected Task<T> TransactionalUnitOfWork<T>(Func<Task<T>> action)
    {
        return UnitOfWork(action, true);
    }

    /// <summary>
    /// Executes <paramref name="action"/> inside a transactional unit of work.
    /// </summary>
    /// <param name="action">The asynchronous operation to execute.</param>
    protected Task TransactionalUnitOfWork(Func<Task> action)
    {
        return UnitOfWork(action, true);
    }

    /// <summary>
    /// Executes <paramref name="action"/> within a reserved action unit of work if available,
    /// or starts and completes a new unit of work.
    /// </summary>
    /// <typeparam name="T">The return type of the asynchronous action.</typeparam>
    /// <param name="action">The asynchronous operation to execute.</param>
    /// <param name="isTransactional">Whether the unit of work should use a database transaction.</param>
    /// <returns>The value returned by <paramref name="action"/>.</returns>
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

        using (var uow = UnitOfWorkManager.Begin(options))
        {
            var result = await action();
            await uow.CompleteAsync();
            return result;
        }
    }

    /// <summary>
    /// Executes <paramref name="action"/> within a reserved action unit of work if available,
    /// or starts and completes a new unit of work.
    /// </summary>
    /// <param name="action">The asynchronous operation to execute.</param>
    /// <param name="isTransactional">Whether the unit of work should use a database transaction.</param>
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

        using (var uow = UnitOfWorkManager.Begin(options))
        {
            await action();
            await uow.CompleteAsync();
        }
    }

    /// <inheritdoc />
    public abstract Task<TResult> HandleAsync(TCommand message, CancellationToken cancellationToken = default);
}

/// <summary>
/// Base class for command handlers returning <see cref="IRamshaResult"/>,
/// adding convenience factory methods for standard Ramsha results and errors.
/// </summary>
/// <typeparam name="TCommand">The command type handled by this instance.</typeparam>
public abstract class RamshaCommandHandler<TCommand> : RamshaCommandHandler<TCommand, IRamshaResult>
    where TCommand : IRamshaCommand<IRamshaResult>
{
    /// <summary>
    /// Gets a standard no-content success result.
    /// </summary>
    protected NoContentResult NoContent => RamshaResults.NoContent;

    /// <summary>
    /// Creates an empty success result.
    /// </summary>
    protected SuccessResult Success()
        => RamshaResults.Success();

    /// <summary>
    /// Creates a typed success result containing <paramref name="value"/>.
    /// </summary>
    /// <typeparam name="TValue">The payload type.</typeparam>
    /// <param name="value">The payload value.</param>
    protected SuccessResult<TValue> Success<TValue>(TValue value)
        => RamshaResults.Success(value);

    /// <summary>
    /// Creates an accepted result describing an asynchronous background job.
    /// </summary>
    /// <param name="job">Metadata describing the accepted job.</param>
    protected AcceptedResult Accepted(JobInfo job)
        => RamshaResults.Accepted(job);

    /// <summary>
    /// Creates a default not-found error result.
    /// </summary>
    protected NotFoundError NotFound()
        => RamshaResults.NotFound();

    /// <summary>
    /// Creates a not-found error result with the specified code, message, and field errors.
    /// </summary>
    protected NotFoundError NotFound(
        string code = NOT_FOUND,
        string? message = null,
        IEnumerable<NamedError>? errors = null)
        => RamshaResults.NotFound(code, message, errors);

    /// <summary>
    /// Creates a default validation/invalid error result.
    /// </summary>
    protected InvalidError Invalid()
        => RamshaResults.Invalid();

    /// <summary>
    /// Creates a validation/invalid error result with the specified code, message, and field errors.
    /// </summary>
    protected InvalidError Invalid(
        string code = INVALID,
        string? message = null,
        IEnumerable<NamedError>? errors = null)
        => RamshaResults.Invalid(code, message, errors);

    /// <summary>
    /// Creates a default unauthenticated error result.
    /// </summary>
    protected UnauthenticatedError Unauthenticated()
        => RamshaResults.Unauthenticated();

    /// <summary>
    /// Creates an unauthenticated error result with the specified code, message, and field errors.
    /// </summary>
    protected UnauthenticatedError Unauthenticated(
        string code = UNAUTHENTICATED,
        string? message = null,
        IEnumerable<NamedError>? errors = null)
        => RamshaResults.Unauthenticated(code, message, errors);

    /// <summary>
    /// Creates a default forbidden error result.
    /// </summary>
    protected ForbiddenError Forbidden()
        => RamshaResults.Forbidden();

    /// <summary>
    /// Creates a forbidden error result with the specified code, message, and field errors.
    /// </summary>
    protected ForbiddenError Forbidden(
        string code = FORBIDDEN,
        string? message = null,
        IEnumerable<NamedError>? errors = null)
        => RamshaResults.Forbidden(code, message, errors);

    /// <summary>
    /// Creates a default internal error result.
    /// </summary>
    protected InternalError InternalError()
        => RamshaResults.InternalError();

    /// <summary>
    /// Creates an internal error result with the specified code, message, and field errors.
    /// </summary>
    protected InternalError InternalError(
        string code = INTERNAL_ERROR,
        string? message = null,
        IEnumerable<NamedError>? errors = null)
        => RamshaResults.InternalError(code, message, errors);
}
