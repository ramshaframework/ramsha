using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

/// <summary>
/// Represents an HTTP 401 unauthenticated error result.
/// </summary>
[method: JsonConstructor]
public record UnauthenticatedError(
    string Code = UNAUTHENTICATED,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.Unauthenticated,
    Code,
    Message,
    Errors,
    Context)
{
    /// <summary>Initializes an <see cref="UnauthenticatedError"/> carrying localization format arguments.</summary>
    public UnauthenticatedError(
        string Code = UNAUTHENTICATED,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    /// <summary>Implicitly wraps this error in a completed <see cref="Task{IRamshaResult}"/>.</summary>
    public static implicit operator Task<IRamshaResult>(UnauthenticatedError error)
        => Task.FromResult<IRamshaResult>(error);
}
