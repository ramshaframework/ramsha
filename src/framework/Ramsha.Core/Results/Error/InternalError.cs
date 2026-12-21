using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

/// <summary>
/// Represents an HTTP 500 internal server error result.
/// </summary>
[method: JsonConstructor]
public record InternalError(
    string Code = INTERNAL_ERROR,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.InternalError,
    Code,
    Message,
    Errors,
    Context)
{
    /// <summary>Initializes an <see cref="InternalError"/> carrying localization format arguments.</summary>
    public InternalError(
        string Code = INTERNAL_ERROR,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    /// <summary>Implicitly wraps this error in a completed <see cref="Task{IRamshaResult}"/>.</summary>
    public static implicit operator Task<IRamshaResult>(InternalError error)
        => Task.FromResult<IRamshaResult>(error);
}
