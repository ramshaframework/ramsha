using LiteBus.Queries.Abstractions;
using Ramsha.LocalMessaging.Abstractions;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Defines a handler for queries returning <typeparamref name="TResult"/>.
/// </summary>
/// <typeparam name="TQuery">The query type handled by this instance.</typeparam>
/// <typeparam name="TResult">The result type produced when the query is handled.</typeparam>
public interface IRamshaQueryHandler<TQuery, TResult> : IQueryHandler<TQuery, TResult>, IRamshaRequestHandler
    where TQuery : IRamshaQuery<TResult>
{
}

/// <summary>
/// Defines a handler for queries returning an <see cref="IRamshaResult"/>.
/// </summary>
/// <typeparam name="TQuery">The query type handled by this instance.</typeparam>
public interface IRamshaQueryHandler<TQuery> : IRamshaQueryHandler<TQuery, IRamshaResult>
    where TQuery : IRamshaQuery<IRamshaResult>
{
}
