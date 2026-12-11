namespace Ramsha.Permissions.Contracts;

/// <summary>Request-scoped grant preloading and invalidation shared with mutation integrations.</summary>
public interface IPermissionBatchPreloader
{
    Task PreloadAsync(
        IEnumerable<(string ProviderName, string ProviderKey)> targets,
        CancellationToken cancellationToken = default);
    void Clear();
}
