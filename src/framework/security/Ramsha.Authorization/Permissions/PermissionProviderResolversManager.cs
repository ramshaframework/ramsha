using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.Authorization;

/// <summary>
/// Resolves and validates uniqueness of registered <see cref="IPermissionValueResolver"/> instances.
/// </summary>
public class PermissionProviderResolversManager
{
    private readonly Lazy<List<IPermissionValueResolver>> _lazyResolvers;

    /// <summary>
    /// Gets the ordered permission value resolvers used during permission checks.
    /// </summary>
    public IReadOnlyList<IPermissionValueResolver> PermissionResolvers => _lazyResolvers.Value;

    /// <summary>
    /// Gets the configured <see cref="RamshaPermissionOptions"/>.
    /// </summary>
    protected RamshaPermissionOptions Options { get; }

    /// <summary>
    /// Gets the scoped service provider used to resolve registered value resolvers.
    /// </summary>
    protected IServiceProvider ServiceProvider { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionProviderResolversManager"/>.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="options">Configured permission options.</param>
    public PermissionProviderResolversManager(
        IServiceProvider serviceProvider,
        IOptions<RamshaPermissionOptions> options)
    {
        Options = options.Value;
        ServiceProvider = serviceProvider;
        _lazyResolvers = new(GetResolvers, true);
    }

    /// <summary>
    /// Instantiates all configured value resolvers and rejects duplicate provider names.
    /// </summary>
    protected virtual List<IPermissionValueResolver> GetResolvers()
    {
        var providers = Options.ValueResolvers
            .Distinct()
            .Select(type => (ServiceProvider.GetRequiredService(type) as IPermissionValueResolver)!)
            .ToList();

        if (providers.GroupBy(p => p.GetProviderName(), StringComparer.Ordinal).Any(group => group.Count() > 1))
        {
            throw new InvalidOperationException("Duplicate permission value provider name detected.");
        }

        return providers;
    }
}
