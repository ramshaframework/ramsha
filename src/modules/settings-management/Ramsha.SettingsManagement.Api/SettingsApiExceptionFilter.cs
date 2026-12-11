using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Ramsha.SettingsManagement.Api;

public sealed class SettingsApiExceptionFilter : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not RamshaErrorException error) return;
        var result = context.HttpContext.RequestServices.GetService<IRamshaErrorLocalizer>()?.Localize(error.ToResult()) ?? error.ToResult();
        context.Result = new ObjectResult(new { message = result.Message ?? result.Code }) { StatusCode = (int)error.Status };
        context.ExceptionHandled = true;
    }
}
