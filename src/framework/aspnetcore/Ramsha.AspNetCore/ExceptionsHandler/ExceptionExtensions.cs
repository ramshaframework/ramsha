using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha.AspNetCore;

public static class ExceptionExtensions
{
    public static InternalError ToInternalError(
        this Exception _,
        string? message = null,
        string code = INTERNAL_ERROR,
        IEnumerable<NamedError>? errors = null,
        RamshaErrorContext? context = null
    ) => new(Message: message, Code: code, Errors: errors, Context: context);


    public static RamshaErrorResult ToKnownError(
        this Exception ex,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        RamshaErrorContext? context = null
    )
    {
        if (ex is RamshaErrorException resultException)
            return resultException.ToResult();

        // Base exceptions opt in with a code or arguments; do not expose messages
        // from legacy uncoded/internal exceptions that were previously sanitized.
        if (ex is RamshaException ramshaException &&
            (!string.IsNullOrWhiteSpace(ramshaException.Code) || ramshaException.LocalizationArguments is { Length: > 0 }))
        {
            var result = ramshaException.ToResult();
            return result with { Message = message ?? result.Message, Errors = errors ?? result.Errors, Context = context ?? result.Context };
        }

        return ex.ToInternalError(message: message, errors: errors, context: context);
    }
}
