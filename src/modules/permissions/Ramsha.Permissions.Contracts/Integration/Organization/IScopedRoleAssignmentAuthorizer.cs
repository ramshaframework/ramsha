namespace Ramsha.Permissions.Contracts;

/// <summary>Write-only role-assignment delegation guard consumed by optional Organization integration.
/// Actor/capability/scope reads belong to IPermissionManagementAccess.</summary>
public interface IScopedRoleAssignmentAuthorizer
{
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
