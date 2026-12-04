using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

public class RamshaResults
{
    public static SuccessResult Success() => new();
    public static NoContentResult NoContent => new();

    public static PagedResult<T> Paged<T>(List<T> value,RamshaPagedInfo info)
    => new (value,info);
    public static SuccessResult<TValue> Success<TValue>(TValue value) => new(value);

    public static AcceptedResult Accepted(JobInfo job) => new(job);

    public static RamshaErrorResult Error(
        RamshaResultStatus status,
        string? message = null,
        string code = ERROR,
        RamshaErrorContext? context = null,
        IEnumerable<NamedError>? errors = null
    ) =>
        ((ushort)status) is 0 or 1 or (>= 400 and < 2000)
            ? new(Status: status, Message: message, Code: code, Context: context, Errors: errors)
            : throw new ArgumentOutOfRangeException(nameof(status));

    public static InvalidError Invalid(
        string code = INVALID,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    public static UnauthenticatedError Unauthenticated(
        string code = UNAUTHENTICATED,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    public static ForbiddenError Forbidden(
        string code = FORBIDDEN,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    public static NotFoundError NotFound(
        string code = NOT_FOUND,
        string? message = null,
        IEnumerable<NamedError>? errors = null) => new(code, message, errors);

    public static InternalError InternalError(
      string code = INTERNAL_ERROR,
      string? message = null,
      IEnumerable<NamedError>? errors = null) => new(code, message, errors);



    // Retain the original overloads/signatures. Calls without arguments select
    // those normal-form overloads rather than these expanded params overloads.
    public static RamshaErrorResult Error(
        RamshaResultStatus status,
        string? message = null,
        string code = ERROR,
        RamshaErrorContext? context = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => Error(status, message, code, context, errors) with { LocalizationArguments = arguments };

    public static InvalidError Invalid(
        string code = INVALID,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    public static UnauthenticatedError Unauthenticated(
        string code = UNAUTHENTICATED,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    public static ForbiddenError Forbidden(
        string code = FORBIDDEN,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    public static NotFoundError NotFound(
        string code = NOT_FOUND,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

    public static InternalError InternalError(
        string code = INTERNAL_ERROR,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        params object?[] arguments)
        => new(code, message, errors) { LocalizationArguments = arguments };

}



