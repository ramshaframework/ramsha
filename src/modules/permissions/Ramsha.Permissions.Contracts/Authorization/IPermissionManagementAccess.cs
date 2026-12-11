using System.Security.Claims;

namespace Ramsha.Permissions.Contracts;

public sealed record ActorPermissionCapabilities(
    Guid ActorUserId,
    bool HasBootstrapClaim,
    bool HasManageGlobal,
    bool CanReadCatalog,
    IReadOnlyList<string> ManageableProviders);

/// <summary>Actor liveness, UI capabilities, and exact-scope access reads.
/// Replace independently from target mutation authorization; never grants membership.</summary>
public interface IPermissionManagementAccess
{
    Task<(ClaimsPrincipal Actor, Guid ActorUserId)> RequireAuthenticatedActiveActorAsync(CancellationToken cancellationToken = default);
    Task<ActorPermissionCapabilities> EvaluateActorCapabilitiesAsync(ClaimsPrincipal actor, Guid actorId, CancellationToken cancellationToken = default);
    Task<bool> CanReadScopeAsync(ClaimsPrincipal actor, Guid actorId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);
    Task<bool> CanUpdateScopeAsync(ClaimsPrincipal actor, Guid actorId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);
}
