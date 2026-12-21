using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Security.Claims;

/// <summary>
/// Context passed to <see cref="IRamshaClaimsPrincipalTransformer.TransformAsync"/>.
/// </summary>
public class RamshaClaimsPrincipalContext
{
    /// <summary>
    /// Gets or sets the <see cref="ClaimsPrincipal"/> being built or transformed.
    /// </summary>
    public ClaimsPrincipal ClaimsPrincipal { get; set; }

    /// <summary>
    /// Gets the service provider available to transformers.
    /// </summary>
    public IServiceProvider ServiceProvider { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaClaimsPrincipalContext"/>.
    /// </summary>
    /// <param name="claimsIdentity">The principal being transformed.</param>
    /// <param name="serviceProvider">The service provider for resolving dependencies.</param>
    public RamshaClaimsPrincipalContext(
        ClaimsPrincipal claimsIdentity,
        IServiceProvider serviceProvider)
    {
        ClaimsPrincipal = claimsIdentity;
        ServiceProvider = serviceProvider;
    }

    /// <summary>
    /// Resolves a required service of type <typeparamref name="T"/> from <see cref="ServiceProvider"/>.
    /// </summary>
    /// <typeparam name="T">The service type to resolve.</typeparam>
    public virtual T GetRequiredService<T>()
        where T : notnull
    {
        return ServiceProvider.GetRequiredService<T>();
    }
}
