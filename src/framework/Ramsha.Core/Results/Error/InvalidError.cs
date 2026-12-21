using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

/// <summary>
/// Represents an HTTP 400 invalid request or validation error result.
/// </summary>
[method: JsonConstructor]
public record InvalidError(
    string Code = INVALID,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.Invalid,
    Code,
    Message,
    Errors,
    Context)
{
    /// <summary>Initializes an <see cref="InvalidError"/> carrying localization format arguments.</summary>
    public InvalidError(
        string Code = INVALID,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    /// <summary>Implicitly wraps this error in a completed <see cref="Task{IRamshaResult}"/>.</summary>
    public static implicit operator Task<IRamshaResult>(InvalidError error)
        => Task.FromResult<IRamshaResult>(error);
}
