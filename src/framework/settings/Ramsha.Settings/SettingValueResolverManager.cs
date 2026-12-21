using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.Settings;

/// <summary>
/// Default <see cref="ISettingValueResolverManager"/> resolving and deduplicating registered value resolvers.
/// </summary>
public class SettingValueResolverManager : ISettingValueResolverManager
{
    private readonly Lazy<List<ISettingValueResolver>> _lazyResolvers;

    /// <inheritdoc />
    public IReadOnlyList<ISettingValueResolver> Resolvers => _lazyResolvers.Value;

    /// <summary>
    /// Gets the configured <see cref="RamshaSettingsOptions"/>.
    /// </summary>
    protected RamshaSettingsOptions Options { get; }

    /// <summary>
    /// Gets the scoped service provider used to resolve registered value resolver types.
    /// </summary>
    protected IServiceProvider ServiceProvider { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="SettingValueResolverManager"/>.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="options">Configured settings options.</param>
    public SettingValueResolverManager(
        IServiceProvider serviceProvider,
        IOptions<RamshaSettingsOptions> options)
    {
        Options = options.Value;
        ServiceProvider = serviceProvider;
        _lazyResolvers = new(GetResolvers, true);
    }

    /// <summary>
    /// Resolves all configured value resolver instances and ensures provider names are unique.
    /// </summary>
    protected virtual List<ISettingValueResolver> GetResolvers()
    {
        var providers = Options.ValueResolvers
            .Select(type => (ServiceProvider.GetRequiredService(type) as ISettingValueResolver)!)
            .ToList();

        var multipleResolvers = providers.GroupBy(p => p.GetProviderName()).FirstOrDefault(x => x.Count() > 1);
        if (multipleResolvers != null)
        {
            throw new Exception("Duplicate permission value provider name detected");
        }

        return providers;
    }
}
