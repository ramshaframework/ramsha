using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.AspNetCore;

/// <summary>
/// Wraps each HTTP request in a dedicated unit of work, buffering write responses until commit
/// succeeds and rolling back on error status codes or unhandled exceptions.
/// </summary>
public class UnitOfWorkMiddleware(RequestDelegate next)
{
    /// <summary>
    /// Executes the remainder of the pipeline inside the request's unit of work.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Response.HasStarted)
        {
            throw new InvalidOperationException("Request UoW middleware must run before the response starts.");
        }

        var manager = context.RequestServices.GetRequiredService<IUnitOfWorkManager>();
        var options = context.RequestServices.GetService<IOptions<RamshaRequestUnitOfWorkOptions>>()?.Value
            ?? new RamshaRequestUnitOfWorkOptions();
        var policy = options.GetPolicy(context);
        if (policy.RequireAtomicTransaction && !policy.IsTransactional)
        {
            throw new InvalidOperationException("An atomic request must be transactional.");
        }

        if (policy.BufferResponse && options.MaxBufferedResponseBytes <= 0)
        {
            throw new InvalidOperationException("MaxBufferedResponseBytes must be positive.");
        }

        // A request must own its completion. Silently joining an external unit
        // could publish a success before that unit commits.
        if (manager.Current is not null)
        {
            throw new InvalidOperationException("Request UoW middleware must run before database access and cannot join an already active unit.");
        }

        using var uow = manager.Begin(new UnitOfWorkOptions
        {
            IsTransactional = policy.IsTransactional,
            IsolationLevel = policy.IsolationLevel,
            Timeout = policy.Timeout
        });
        if (policy.RequireAtomicTransaction)
        {
            uow.RequireAtomicTransaction();
        }

        var previous = context.Features.Get<IRequestUnitOfWorkFeature>();
        var completion = new RequestUnitOfWorkFeature();
        context.Features.Set<IRequestUnitOfWorkFeature>(completion);
        var response = context.Features.Get<IHttpResponseFeature>()!;
        var body = context.Features.Get<IHttpResponseBodyFeature>()!;
        using var buffered = policy.BufferResponse
            ? new BufferedUnitOfWorkResponse(response, options.MaxBufferedResponseBytes)
            : null;
        if (buffered is not null)
        {
            context.Features.Set<IHttpResponseFeature>(buffered);
            context.Features.Set<IHttpResponseBodyFeature>(buffered);
        }

        void RestoreResponse()
        {
            context.Features.Set(response);
            context.Features.Set(body);
        }

        try
        {
            await next(context);
            using (completion.EnterCompletionScopes())
            {
                if (buffered is not null)
                {
                    await buffered.PrepareAsync(context.RequestAborted);
                }

                context.RequestAborted.ThrowIfCancellationRequested();
                if (context.Response.StatusCode >= 400)
                {
                    await uow.RollbackAsync(CancellationToken.None);
                }
                else
                {
                    if (uow.IsRolledBack)
                    {
                        throw new InvalidOperationException("A rolled-back request cannot return a successful response.");
                    }

                    await uow.CompleteAsync(context.RequestAborted);
                }
            }

            RestoreResponse();
            if (buffered is not null)
            {
                await buffered.PublishAsync(body, context.RequestAborted);
            }
        }
        catch
        {
            // Restore before the outer exception handler runs: no successful body,
            // status or headers from the discarded response may leak into the error.
            RestoreResponse();
            if (!uow.IsCompleted)
            {
                using (completion.EnterCompletionScopes())
                {
                    await uow.RollbackAsync(CancellationToken.None);
                }
            }

            // A failure after IsCompleted (callbacks or disconnected client) cannot
            // undo commit. Never start a new unit or retry the business operation.
            throw;
        }
        finally
        {
            RestoreResponse();
            context.Features.Set(previous);
        }
    }
}

/// <summary>
/// Extension methods for adding <see cref="UnitOfWorkMiddleware"/> to an application pipeline.
/// </summary>
public static class UnitOfWorkMiddlewareExtensions
{
    /// <summary>
    /// Place after routing, before authentication/organization/authorization.
    /// Keep an exception handler outside it. The standard Ramsha pipeline does so.
    /// </summary>
    public static IApplicationBuilder UseUnitOfWork(this IApplicationBuilder builder)
        => builder.UseMiddleware<UnitOfWorkMiddleware>();
}
