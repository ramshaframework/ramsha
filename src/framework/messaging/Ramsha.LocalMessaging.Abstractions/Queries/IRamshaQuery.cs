using LiteBus.Queries.Abstractions;

namespace Ramsha.LocalMessaging.Abstractions;

/// <summary>
/// Marker interface for queries that return a typed result.
/// </summary>
/// <typeparam name="TResult">The result type produced when the query is handled.</typeparam>
public interface IRamshaQuery<TResult> : IQuery<TResult>, IRamshaRequest
{
}

/// <summary>
/// Marker interface for queries that return an <see cref="IRamshaResult"/>.
/// </summary>
public interface IRamshaQuery : IRamshaQuery<IRamshaResult>
{
}
