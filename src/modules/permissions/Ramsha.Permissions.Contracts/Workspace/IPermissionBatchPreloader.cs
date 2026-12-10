namespace Ramsha.Permissions.Contracts;
/// <summary>
/// Request-scope permission-grant preload and invalidation port used by consumers that do not
/// own the Permissions implementation, including Identity's role lifecycle integration.
/// </summary>
public interface IPermissionBatchPreloader
{
    Task PreloadAsync(
        IEnumerable<(string ProviderName, string ProviderKey)> targets,
        CancellationToken cancellationToken = default);
    void Clear();
}

public interface IPermissionEvaluationCacheInvalidator { void Clear(); }
