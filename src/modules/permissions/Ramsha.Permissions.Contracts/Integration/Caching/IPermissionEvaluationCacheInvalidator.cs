namespace Ramsha.Permissions.Contracts;

/// <summary>Request-scoped evaluation invalidation after committed membership or grant changes.</summary>
public interface IPermissionEvaluationCacheInvalidator { void Clear(); }
