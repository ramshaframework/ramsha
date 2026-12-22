namespace Ramsha.Permissions.Contracts;

/// <summary>Request-scoped grant preloading and invalidation shared with mutation integrations.</summary>
public interface IPermissionBatchPreloader
{
    /// <summary>Loads permission assignments for the specified provider/key pairs into the request cache.</summary>
    Task PreloadAsync(
        IEnumerable<(string ProviderName, string ProviderKey)> targets,
        CancellationToken cancellationToken = default);

    /// <summary>Clears cached permission grants for the current request scope.</summary>
    void Clear();
}
