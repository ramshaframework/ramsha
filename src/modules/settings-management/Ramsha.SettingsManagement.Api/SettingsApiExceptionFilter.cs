using Ramsha.AspNetCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Ramsha.SettingsManagement.Api;

public sealed class SettingsApiExceptionFilter : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not RamshaErrorException error) return;
        var result = error.ToResult().LocalizeForResponse(context.HttpContext);
        context.Result = new ObjectResult(new { message = result.Message ?? result.Code }) { StatusCode = (int)error.Status };
        context.ExceptionHandled = true;
    }
}
