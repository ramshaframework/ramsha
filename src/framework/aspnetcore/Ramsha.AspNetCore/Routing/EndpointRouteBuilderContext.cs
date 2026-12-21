namespace Microsoft.AspNetCore.Routing;

/// <summary>
/// Context supplied to endpoint configuration callbacks registered in <see cref="RamshaEndpointRouterOptions"/>.
/// </summary>
public class EndpointRouteBuilderContext
{
    /// <summary>Gets the ASP.NET Core endpoint route builder.</summary>
    public IEndpointRouteBuilder Endpoints { get; }

    /// <summary>Gets the scoped service provider created while mapping endpoints.</summary>
    public IServiceProvider ScopeServiceProvider { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="EndpointRouteBuilderContext"/>.
    /// </summary>
    public EndpointRouteBuilderContext(
        IEndpointRouteBuilder endpoints,
        IServiceProvider scopeServiceProvider)
    {
        Endpoints = endpoints;
        ScopeServiceProvider = scopeServiceProvider;
    }
}

/// <summary>
/// Options collecting modular endpoint route configuration delegates.
/// </summary>
public class RamshaEndpointRouterOptions
{
    /// <summary>Gets the list of endpoint mapping callbacks executed by <c>UseRamshaEndpoints</c>.</summary>
    public List<Action<EndpointRouteBuilderContext>> EndpointConfigureActions { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaEndpointRouterOptions"/>.
    /// </summary>
    public RamshaEndpointRouterOptions()
    {
        EndpointConfigureActions = [];
    }
}
