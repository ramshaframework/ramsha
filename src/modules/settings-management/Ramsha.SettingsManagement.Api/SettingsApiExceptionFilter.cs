using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Ramsha.AspNetCore;

namespace Ramsha.SettingsManagement.Api;

/// <summary>
/// Exception filter translating <see cref="RamshaErrorException"/> instances into localized HTTP error responses.
/// </summary>
public sealed class SettingsApiExceptionFilter : ExceptionFilterAttribute
{
    /// <inheritdoc />
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not RamshaErrorException error)
        {
            return;
        }

        var result = error.ToResult().LocalizeForResponse(context.HttpContext);
        context.Result = new ObjectResult(new { message = result.Message ?? result.Code }) { StatusCode = (int)error.Status };
        context.ExceptionHandled = true;
    }
}
