using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Ramsha.AspNetCore;

namespace Ramsha.AspNetCore.Mvc;

public class RamshaActionResult : ObjectResult
{
    public RamshaActionResult(
        [ActionResultObjectValue] IRamshaResult result,
        HttpContext httpContext
    ) : base(
            result is IRamshaErrorResult error ? new RamshaActionResultError(error, httpContext)
            : result is IRamshaValueSuccessResult valueSuccessResult ? valueSuccessResult.Value : result)
    {
        MapResult(result, httpContext);
    }

    protected virtual void MapResult(IRamshaResult result, HttpContext httpContext)
    {
        if (result is IRamshaPagedResult pagedResult)
        {
            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            httpContext.Response.Headers.Append("PagedInfo", JsonSerializer.Serialize(pagedResult.PagedInfo, options));
            httpContext.Response.Headers.Append("Access-Control-Expose-Headers", "PagedInfo");
        }
        StatusCode = result.GetHttpStatusCode();
    }
}

public class RamshaActionResultError
{
    // Preserve the existing public constructor, including its binary signature.
    public RamshaActionResultError(RamshaErrorResult error, HttpContext context)
        : this((IRamshaErrorResult)error, context) { }

    public RamshaActionResultError(IRamshaErrorResult error, HttpContext context)
    {
        var localized = error.LocalizeForResponse(context);
        var serverError = error.GetHttpStatusCode() >= 500;
        ConnectionId = serverError ? context.Connection.Id : null;
        TraceId = serverError ? context.TraceIdentifier : null;
        Code = localized.Code;
        Message = localized.Message;
        Errors = localized.Errors;
        Context = localized.Context is null ? null : new(
            CorrelationId: localized.Context.CorrelationId,
            ExceptionMeta: localized.Context.ExceptionMeta,
            SourceName: localized.Context.SourceName);
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectionId { get; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; }
    public string? Code { get; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IEnumerable<NamedError>? Errors { get; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RamshaErrorContext? Context { get; }
}
