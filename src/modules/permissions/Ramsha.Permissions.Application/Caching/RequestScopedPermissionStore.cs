using Ramsha.Authorization;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Request-scoped memoizing <see cref="IPermissionStateStore"/> supporting batched preloading.
/// </summary>
public sealed class RequestScopedPermissionStore(IPermissionRepository grants)
    : IPermissionStore, IPermissionStateStore, IPermissionBatchPreloader
{
    private readonly Dictionary<(string Provider, string Key), Dictionary<string, PermissionStatus>> _cache = new();

    /// <inheritdoc />
    public async Task<bool> IsAssignedAsync(string permissionName, string providerName, string providerKey)
        => await GetStateAsync(permissionName, providerName, providerKey) == PermissionStatus.Allow;

    /// <inheritdoc />
    public async Task<PermissionStatus> GetStateAsync(string permissionName, string providerName, string providerKey)
    {
        if (string.IsNullOrWhiteSpace(permissionName) || string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey))
        {
            return PermissionStatus.None;
        }

        await PreloadAsync([(providerName, providerKey)]);
        return _cache[(providerName, providerKey)].GetValueOrDefault(permissionName);
    }

    /// <inheritdoc />
    public async Task PreloadAsync(IEnumerable<(string ProviderName, string ProviderKey)> targets, CancellationToken cancellationToken = default)
    {
        foreach (var group in targets.Where(x => !string.IsNullOrEmpty(x.ProviderName) && !string.IsNullOrEmpty(x.ProviderKey))
            .Distinct().Where(x => !_cache.ContainsKey(x)).GroupBy(x => x.ProviderName, StringComparer.Ordinal))
        {
            foreach (var keys in group.Select(x => x.ProviderKey).Chunk(200))
            {
                var provider = group.Key;
                var rows = await grants.ReadOnlyListAsync(p => p.ProviderName == provider && p.ProviderKey != null && keys.Contains(p.ProviderKey), cancellationToken: cancellationToken);
                // A denial wins over a corrupt duplicate allow inside this direct target only.
                foreach (var key in keys)
                {
                    _cache[(provider, key)] = rows.Where(p => p.ProviderKey == key)
                        .GroupBy(p => p.Name, StringComparer.Ordinal)
                        .ToDictionary(g => g.Key, g => g.Any(p => p.IsDenied) ? PermissionStatus.Deny : PermissionStatus.Allow, StringComparer.Ordinal);
                }
            }
        }
    }

    /// <inheritdoc />
    public void Clear() => _cache.Clear();
}
