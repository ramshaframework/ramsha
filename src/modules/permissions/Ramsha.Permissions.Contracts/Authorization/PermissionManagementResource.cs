using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Permission management operation being authorized.</summary>
public enum PermissionManagementOperation
{
    /// <summary>Read permission definitions, providers, target options, or audit logs.</summary>
    ReadCatalog,

    /// <summary>Read direct permission assignments for a specific provider and key.</summary>
    ReadAssignments,

    /// <summary>Assign, revoke, or update permission assignments for a specific provider and key.</summary>
    UpdateAssignments
}

/// <summary>Host authorization may inspect the target AND proposed changes to enforce scope access
/// and delegation limits. Keys identify assignments, not the current runtime permission scope.</summary>
public sealed record PermissionManagementResource(
    PermissionManagementOperation Operation,
    string? ProviderName = null,
    string? ProviderKey = null,
    IReadOnlyList<PermissionInput>? Changes = null);

/// <summary>Called before every application entry point. Replace/decorate for ERP-specific target
/// checks, or configure the default policy with a resource-aware authorization handler.</summary>
public interface IPermissionManagementAuthorizer
{
    /// <summary>Authorizes the requested operation against <paramref name="resource"/>, throwing 401/403 on denial.</summary>
    Task AuthorizeAsync(PermissionManagementResource resource, CancellationToken cancellationToken = default);
}
