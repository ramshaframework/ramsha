using Ramsha.Authorization;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
namespace Ramsha.Permissions.Application;
public sealed class RequestScopedPermissionStore(IPermissionRepository grants) : IPermissionStore, IPermissionBatchPreloader
{
    private readonly Dictionary<(string Provider, string Key), HashSet<string>> cache = new();
    public async Task<bool> IsAssignedAsync(string permissionName, string providerName, string providerKey)
    {
        if (string.IsNullOrWhiteSpace(permissionName) || string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey)) return false;
        await PreloadAsync([(providerName, providerKey)]);
        return cache[(providerName, providerKey)].Contains(permissionName);
    }
    public async Task PreloadAsync(IEnumerable<(string ProviderName, string ProviderKey)> targets, CancellationToken cancellationToken = default)
    {
        foreach (var group in targets.Where(x => !string.IsNullOrEmpty(x.ProviderName) && !string.IsNullOrEmpty(x.ProviderKey))
            .Distinct().Where(x => !cache.ContainsKey(x)).GroupBy(x => x.ProviderName, StringComparer.Ordinal))
        {
            foreach (var keys in group.Select(x => x.ProviderKey).Chunk(200))
            {
                var provider = group.Key;
                var rows = await grants.ReadOnlyListAsync(p => p.ProviderName == provider && p.ProviderKey != null && keys.Contains(p.ProviderKey), cancellationToken: cancellationToken);
                // Do not poison negative entries when the query fails/cancels.
                foreach (var key in keys) cache[(provider, key)] = rows.Where(p => p.ProviderKey == key).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            }
        }
    }
    public void Clear() => cache.Clear();
}
