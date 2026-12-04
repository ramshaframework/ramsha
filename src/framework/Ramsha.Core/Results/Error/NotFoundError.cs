using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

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
    Context
)
{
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