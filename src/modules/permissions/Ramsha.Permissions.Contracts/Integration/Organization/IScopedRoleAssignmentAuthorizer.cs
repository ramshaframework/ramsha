namespace Ramsha.Permissions.Contracts;

/// <summary>Permission delegation policy consumed by optional Organization integration.</summary>
public interface IScopedRoleAssignmentAuthorizer
{
    Task<ScopedRoleAssignmentActor> GetCurrentActorAsync(CancellationToken cancellationToken = default);
    Task<ScopedRoleAssignmentCapabilities> EvaluateCapabilitiesAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default);
    Task<bool> CanReadScopeAsync(
        Guid actorUserId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default);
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
