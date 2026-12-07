using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

public enum PermissionManagementOperation { ReadCatalog, ReadAssignments, UpdateAssignments }

/// <summary>Host authorization may inspect the target AND proposed changes to enforce scope access
/// and delegation limits. Keys identify assignments, not the current runtime permission scope.</summary>
public sealed record PermissionManagementResource(
    PermissionManagementOperation Operation, string? ProviderName = null, string? ProviderKey = null,
    IReadOnlyList<PermissionInput>? Changes = null);

/// <summary>Called before every application entry point. Replace/decorate for ERP-specific target
/// checks, or configure the default policy with a resource-aware authorization handler.</summary>
public interface IPermissionManagementAuthorizer
{
    Task AuthorizeAsync(PermissionManagementResource resource, CancellationToken cancellationToken = default);
}
