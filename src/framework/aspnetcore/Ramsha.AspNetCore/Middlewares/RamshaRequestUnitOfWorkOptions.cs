using System.Data;
using Microsoft.AspNetCore.Http;

namespace Ramsha.AspNetCore;

/// <summary>Endpoint metadata overriding the request defaults. Routing must run
/// before the UoW middleware, authentication/organization/database access after it.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class RequestUnitOfWorkAttribute : Attribute
{
    public bool IsTransactional { get; set; } = true;
    public bool BufferResponse { get; set; } = true;
    public bool RequireAtomicTransaction { get; set; } = true;
}

public sealed record RequestUnitOfWorkPolicy(bool IsTransactional, bool BufferResponse,
    bool RequireAtomicTransaction, IsolationLevel? IsolationLevel = null, long? Timeout = null);

public sealed class RamshaRequestUnitOfWorkOptions
{
    /// <summary>Hard limit, including BodyWriter/SendFile writes. Exceeding it fails
    /// before commit. Streaming endpoints must explicitly opt out of buffering.</summary>
    public int MaxBufferedResponseBytes { get; set; } = 8 * 1024 * 1024;

    /// <summary>Optional host policy; takes precedence over endpoint metadata.</summary>
    public Func<HttpContext, RequestUnitOfWorkPolicy>? SelectPolicy { get; set; }

    public RequestUnitOfWorkPolicy GetPolicy(HttpContext context)
    {
        if (SelectPolicy is { } select) return select(context);
        if (context.GetEndpoint()?.Metadata.GetMetadata<RequestUnitOfWorkAttribute>() is { } metadata)
            return new(metadata.IsTransactional, metadata.BufferResponse, metadata.RequireAtomicTransaction);
        var method = context.Request.Method;
        var read = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);
        // Writes are fail-closed: one supported physical transaction, buffered
        // success. Read-only POSTs can explicitly select a read policy.
        return new(!read, !read, !read);
    }
}

/// <summary>Integrations register validated ambient scopes to re-enter during
/// final save/events/commit. This does not authorize a scope or own completion.</summary>
public interface IRequestUnitOfWorkFeature
{
    void AddCompletionScope(Func<IDisposable> enter);
}

internal sealed class RequestUnitOfWorkFeature : IRequestUnitOfWorkFeature
{
    private readonly List<Func<IDisposable>> scopes = [];
    public void AddCompletionScope(Func<IDisposable> enter)
    {
        ArgumentNullException.ThrowIfNull(enter);
        scopes.Add(enter);
    }

    public IDisposable EnterCompletionScopes()
    {
        var entered = new Stack<IDisposable>();
        try
        {
            foreach (var enter in scopes) entered.Push(enter());
            return new Scope(entered);
        }
        catch { new Scope(entered).Dispose(); throw; }
    }

    private sealed class Scope(Stack<IDisposable> entered) : IDisposable
    {
        public void Dispose()
        {
            while (entered.TryPop(out var scope)) scope.Dispose();
        }
    }
}
