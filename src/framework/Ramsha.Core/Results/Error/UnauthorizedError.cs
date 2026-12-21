using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

/// <summary>
/// Represents an HTTP 403 forbidden error result.
/// </summary>
[method: JsonConstructor]
public record ForbiddenError(
    string Code = FORBIDDEN,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.Forbidden,
    Code,
    Message,
    Errors,
    Context)
{
    /// <summary>Initializes a <see cref="ForbiddenError"/> carrying localization format arguments.</summary>
    public ForbiddenError(
        string Code = FORBIDDEN,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    /// <summary>Implicitly wraps this error in a completed <see cref="Task{IRamshaResult}"/>.</summary>
    public static implicit operator Task<IRamshaResult>(ForbiddenError error)
        => Task.FromResult<IRamshaResult>(error);
}
