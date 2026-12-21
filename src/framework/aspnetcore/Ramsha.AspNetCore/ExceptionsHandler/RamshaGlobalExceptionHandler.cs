using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Ramsha.AspNetCore;

/// <summary>
/// ASP.NET Core <see cref="IExceptionHandler"/> that logs unhandled exceptions and writes
/// localized JSON <see cref="RamshaErrorResult"/> responses.
/// </summary>
public class RamshaGlobalExceptionHandler(
    ILogger<RamshaGlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(exception, "An exception occurred: {Message}", exception.Message);

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        var errorResult = exception.ToKnownError().LocalizeForResponse(httpContext);

        httpContext.Response.StatusCode = errorResult.GetHttpStatusCode();
        httpContext.Response.ContentType = "application/json; charset=utf-8";

        var jsonResult = JsonSerializer.Serialize(errorResult, new JsonSerializerOptions
        {
            ReferenceHandler = ReferenceHandler.IgnoreCycles
        });
        await httpContext.Response.WriteAsync(jsonResult, cancellationToken);

        return true;
    }
}
