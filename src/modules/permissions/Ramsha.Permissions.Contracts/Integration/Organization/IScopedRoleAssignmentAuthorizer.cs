namespace Ramsha.Permissions.Contracts;

/// <summary>Write-only role-assignment delegation guard consumed by optional Organization integration.
/// Actor/capability/scope reads belong to IPermissionManagementAccess.</summary>
public interface IScopedRoleAssignmentAuthorizer
{
    /// <summary>Authorizes creating, updating, or deleting a scoped role assignment for the target user and role.</summary>
    Task AuthorizeWriteAsync(
        Guid actorUserId,
        Guid targetUserId,
        Guid roleId,
        string exactRoleName,
        Guid companyId,
        Guid? branchId,
        bool isActivatingOrCreating,
        CancellationToken cancellationToken = default);
}
