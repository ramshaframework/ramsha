using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Ramsha.AspNetCore;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// MVC <see cref="ObjectResult"/> adapting an <see cref="IRamshaResult"/> into an HTTP status code,
/// localized error payload (for failures), and optional <c>PagedInfo</c> response header.
/// </summary>
public class RamshaActionResult : ObjectResult
{
    /// <summary>
    /// Initializes a new instance of <see cref="RamshaActionResult"/>.
    /// </summary>
    public RamshaActionResult(
        [ActionResultObjectValue] IRamshaResult result,
        HttpContext httpContext)
        : base(
            result is IRamshaErrorResult error
                ? new RamshaActionResultError(error, httpContext)
                : result is IRamshaValueSuccessResult valueSuccessResult
                    ? valueSuccessResult.Value
                    : result)
    {
        MapResult(result, httpContext);
    }

    /// <summary>
    /// Applies HTTP status code and pagination response headers derived from <paramref name="result"/>.
    /// </summary>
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

/// <summary>
/// Serializable HTTP error body emitted by <see cref="RamshaActionResult"/> for failed results.
/// </summary>
public class RamshaActionResultError
{
    /// <summary>
    /// Initializes a new instance of <see cref="RamshaActionResultError"/> from a <see cref="RamshaErrorResult"/>.
    /// </summary>
    // Preserve the existing public constructor, including its binary signature.
    public RamshaActionResultError(RamshaErrorResult error, HttpContext context)
        : this((IRamshaErrorResult)error, context)
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaActionResultError"/> from an <see cref="IRamshaErrorResult"/>.
    /// </summary>
    public RamshaActionResultError(IRamshaErrorResult error, HttpContext context)
    {
        var localized = error.LocalizeForResponse(context);
        var serverError = error.GetHttpStatusCode() >= 500;
        ConnectionId = serverError ? context.Connection.Id : null;
        TraceId = serverError ? context.TraceIdentifier : null;
        Code = localized.Code;
        Message = localized.Message;
        Errors = localized.Errors;
        Context = localized.Context is null
            ? null
            : new(
                CorrelationId: localized.Context.CorrelationId,
                ExceptionMeta: localized.Context.ExceptionMeta,
                SourceName: localized.Context.SourceName);
    }

    /// <summary>Gets the HTTP connection identifier for 5xx responses.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectionId { get; }

    /// <summary>Gets the request trace identifier for 5xx responses.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; }

    /// <summary>Gets the error code.</summary>
    public string? Code { get; }

    /// <summary>Gets the localized error message, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; }

    /// <summary>Gets the collection of detailed named errors, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IEnumerable<NamedError>? Errors { get; }

    /// <summary>Gets additional diagnostic error context, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RamshaErrorContext? Context { get; }
}
