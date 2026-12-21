using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

/// <summary>
/// Static factory methods for constructing standard success and error <see cref="IRamshaResult"/> instances.
/// </summary>
public class RamshaResults
{
    /// <summary>Creates an empty 200 OK success result.</summary>
    public static SuccessResult Success() => new();

    /// <summary>Gets a 204 No Content success result.</summary>
    public static NoContentResult NoContent => new();

    /// <summary>Creates a paged success result carrying <paramref name="value"/> and <paramref name="info"/>.</summary>
    public static PagedResult<T> Paged<T>(List<T> value, RamshaPagedInfo info)
        => new(value, info);

    /// <summary>Creates a 200 OK success result carrying <paramref name="value"/>.</summary>
    public static SuccessResult<TValue> Success<TValue>(TValue value) => new(value);

    /// <summary>Creates a 202 Accepted result for a queued background job.</summary>
    public static AcceptedResult Accepted(JobInfo job) => new(job);

    /// <summary>Creates a generic error result for a valid error <see cref="RamshaResultStatus"/>.</summary>
    public static RamshaErrorResult Error(
        RamshaResultStatus status,
        string? message = null,
        string code = ERROR,
        RamshaErrorContext? context = null,
        IEnumerable<NamedError>? errors = null)
        => ((ushort)status) is 0 or 1 or (>= 400 and < 2000)
            ? new(Status: status, Message: message, Code: code, Context: context, Errors: errors)
            : throw new ArgumentOutOfRangeException(nameof(status));

    /// <summary>Creates a 400 Invalid error result.</summary>
    public static InvalidError Invalid(
        string code = INVALID,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    /// <summary>Creates a 401 Unauthenticated error result.</summary>
    public static UnauthenticatedError Unauthenticated(
        string code = UNAUTHENTICATED,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    /// <summary>Creates a 403 Forbidden error result.</summary>
    public static ForbiddenError Forbidden(
        string code = FORBIDDEN,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    /// <summary>Creates a 404 Not Found error result.</summary>
    public static NotFoundError NotFound(
        string code = NOT_FOUND,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    /// <summary>Creates a 500 Internal Server Error result.</summary>
    public static InternalError InternalError(
        string code = INTERNAL_ERROR,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    // Retain the original overloads/signatures. Calls without arguments select
    // those normal-form overloads rather than these expanded params overloads.

    /// <summary>Creates a generic error result carrying localization format arguments.</summary>
    public static RamshaErrorResult Error(
        RamshaResultStatus status,
        string? message = null,
        string code = ERROR,
        RamshaErrorContext? context = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => Error(status, message, code, context, errors) with { LocalizationArguments = arguments };

    /// <summary>Creates a 400 Invalid error result carrying localization format arguments.</summary>
    public static InvalidError Invalid(
        string code = INVALID,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    /// <summary>Creates a 401 Unauthenticated error result carrying localization format arguments.</summary>
    public static UnauthenticatedError Unauthenticated(
        string code = UNAUTHENTICATED,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    /// <summary>Creates a 403 Forbidden error result carrying localization format arguments.</summary>
    public static ForbiddenError Forbidden(
        string code = FORBIDDEN,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    /// <summary>Creates a 404 Not Found error result carrying localization format arguments.</summary>
    public static NotFoundError NotFound(
        string code = NOT_FOUND,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    /// <summary>Creates a 500 Internal Server Error result carrying localization format arguments.</summary>
    public static InternalError InternalError(
        string code = INTERNAL_ERROR,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };
}
