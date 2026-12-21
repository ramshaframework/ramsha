using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.Security.Claims;

/// <summary>
/// Default <see cref="IRamshaClaimsPrincipalFactory"/> executing registered
/// <see cref="IRamshaClaimsPrincipalTransformer"/> instances in order.
/// </summary>
public class RamshaClaimsPrincipalFactory : IRamshaClaimsPrincipalFactory
{
    /// <summary>
    /// Default authentication type assigned when creating a new <see cref="ClaimsPrincipal"/>.
    /// </summary>
    public static string AuthenticationType => "Ramsha.App";

    /// <summary>
    /// Gets the service provider used to instantiate registered transformers.
    /// </summary>
    protected IServiceProvider ServiceProvider { get; }

    /// <summary>
    /// Gets the configured <see cref="RamshaClaimsPrincipalFactoryOptions"/>.
    /// </summary>
    protected RamshaClaimsPrincipalFactoryOptions Options { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaClaimsPrincipalFactory"/>.
    /// </summary>
    /// <param name="serviceProvider">The service provider.</param>
    /// <param name="abpClaimOptions">Configured claims principal factory options.</param>
    public RamshaClaimsPrincipalFactory(
        IServiceProvider serviceProvider,
        IOptions<RamshaClaimsPrincipalFactoryOptions> abpClaimOptions)
    {
        ServiceProvider = serviceProvider;
        Options = abpClaimOptions.Value;
    }

    /// <inheritdoc />
    public virtual async Task<ClaimsPrincipal> CreateAsync(ClaimsPrincipal? existsClaimsPrincipal = null)
    {
        return await InternalCreateAsync(Options, existsClaimsPrincipal);
    }

    /// <summary>
    /// Creates or transforms a principal using the provided <paramref name="options"/>.
    /// </summary>
    /// <param name="options">Options containing the transformer pipeline to execute.</param>
    /// <param name="existsClaimsPrincipal">An optional existing principal to enrich.</param>
    public virtual async Task<ClaimsPrincipal> InternalCreateAsync(
        RamshaClaimsPrincipalFactoryOptions options,
        ClaimsPrincipal? existsClaimsPrincipal = null)
    {
        var claimsPrincipal = existsClaimsPrincipal ?? new ClaimsPrincipal(new ClaimsIdentity(
            AuthenticationType,
            RamshaClaimsTypes.Username,
            RamshaClaimsTypes.Role));

        var context = new RamshaClaimsPrincipalContext(claimsPrincipal, ServiceProvider);

        foreach (var contributorType in options.Transformers)
        {
            var contributor = (IRamshaClaimsPrincipalTransformer)ServiceProvider.GetRequiredService(contributorType);
            await contributor.TransformAsync(context);
        }

        return context.ClaimsPrincipal;
    }
}
