using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

/// <summary>
/// Represents an HTTP 404 resource-not-found error result.
/// </summary>
[method: JsonConstructor]
public record NotFoundError(
    string Code = NOT_FOUND,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.NotFound,
    Code,
    Message,
    Errors,
    Context)
{
    /// <summary>Initializes a <see cref="NotFoundError"/> carrying localization format arguments.</summary>
    public NotFoundError(
        string Code = NOT_FOUND,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }
}
