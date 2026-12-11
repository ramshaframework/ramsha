using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;


namespace Ramsha.Authorization;

public class PermissionProviderResolversManager
{
    public IReadOnlyList<IPermissionValueResolver> PermissionResolvers => _lazyResolvers.Value;
    private readonly Lazy<List<IPermissionValueResolver>> _lazyResolvers;

    public PermissionProviderResolversManager(
        IServiceProvider serviceProvider,
        IOptions<RamshaPermissionOptions> options)
    {
        Options = options.Value;
        ServiceProvider = serviceProvider;
        _lazyResolvers = new(GetResolvers, true);
    }

    protected RamshaPermissionOptions Options { get; }
    protected IServiceProvider ServiceProvider { get; }

    protected virtual List<IPermissionValueResolver> GetResolvers()
    {
        var providers = Options
            .ValueResolvers
            .Select(type => (ServiceProvider.GetRequiredService(type) as IPermissionValueResolver)!)
            .ToList();

        // A grant provider may have several independent membership sources (global/scoped R).
        // Keep one logical provider for catalogs/allowlists; all sources participate and Deny wins.
        return providers.GroupBy(p => p.GetProviderName(), StringComparer.Ordinal)
            .Select(group => group.Count() == 1 ? group.First() : new CombinedPermissionValueResolver(group.Key, group.ToArray()))
            .ToList();
    }

    private sealed class CombinedPermissionValueResolver(string providerName, IReadOnlyList<IPermissionValueResolver> sources)
        : PermissionValueResolver(providerName)
    {
        public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
        {
            var result = PermissionStatus.None;
            foreach (var source in sources)
            {
                var current = await source.ResolveAsync(context);
                if (current == PermissionStatus.Deny) return PermissionStatus.Deny;
                if (current == PermissionStatus.Allow) result = PermissionStatus.Allow;
            }
            return result;
        }
    }
}
