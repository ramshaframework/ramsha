namespace Ramsha.Permissions.Contracts;

/// <summary>Request-scoped evaluation invalidation after committed membership or grant changes.</summary>
public interface IPermissionEvaluationCacheInvalidator
{
    /// <summary>Clears memoized liveness, organization access, and role lookups for the current request scope.</summary>
    void Clear();
}
