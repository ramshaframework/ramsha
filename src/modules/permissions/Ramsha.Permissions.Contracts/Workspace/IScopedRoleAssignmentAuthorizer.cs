namespace Ramsha.Permissions.Contracts;
/// <summary>Authenticated caller context for scoped role-assignment operations.</summary>
public sealed record ScopedRoleAssignmentActor(Guid UserId, string? UserName);
/// <summary>Authorization capabilities required by Organization's scoped-assignment API.</summary>
public sealed record ScopedRoleAssignmentCapabilities(bool HasManageGlobal, bool CanReadCatalog);
/// <summary>
/// Permissions-owned authorization port used by the Organization integration to protect scoped role-assignment
/// management without referencing the Permissions implementation assembly.
/// </summary>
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
