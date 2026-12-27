using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>Applies the module's in-process JWT rate limit before an action executes.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class JwtAuthRateLimitAttribute(JwtAuthRateLimitOperation operation) : Attribute, IAsyncResourceFilter, IAsyncActionFilter
{
    private static readonly object AddressChecked = new();

    /// <summary>Gets the operation being limited.</summary>
    public JwtAuthRateLimitOperation Operation { get; } = operation;

    /// <inheritdoc />
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var limiter = context.HttpContext.RequestServices.GetService<JwtAuthRateLimiter>();
        if (limiter is null)
        {
            await next();
            return;
        }

        var outcome = await limiter.AcquireAddressAsync(context.HttpContext, Operation, context.HttpContext.RequestAborted);
        if (!outcome.Allowed)
        {
            context.Result = Rejected(context.HttpContext, outcome);
            return;
        }

        context.HttpContext.Items[AddressChecked] = true;
        await next();
    }

    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var limiter = context.HttpContext.RequestServices.GetService<JwtAuthRateLimiter>();
        if (limiter is null)
        {
            await next();
            return;
        }

        var username = Operation == JwtAuthRateLimitOperation.Authenticate
            ? context.ActionArguments.Values.OfType<RamshaJwtAuthenticateRequest>().FirstOrDefault()?.UserName
            : null;
        var outcome = context.HttpContext.Items.ContainsKey(AddressChecked)
            ? await limiter.AcquireUserAsync(Operation, username, context.HttpContext.RequestAborted)
            : await limiter.AcquireAsync(context.HttpContext, Operation, username, context.HttpContext.RequestAborted);
        if (!outcome.Allowed)
        {
            context.Result = Rejected(context.HttpContext, outcome);
            return;
        }

        await next();
    }

    private static IActionResult Rejected(HttpContext context, JwtAuthRateLimitResult outcome)
    {
        if (outcome.RetryAfter is { } retry)
        {
            context.Response.Headers["Retry-After"] = Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        return new RamshaActionResult(
            RamshaResults.Error((RamshaResultStatus)StatusCodes.Status429TooManyRequests, message: "Too many requests", code: "RateLimitExceeded"),
            context);
    }
}
