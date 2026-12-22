using System.Security.Claims;

namespace Ramsha.Permissions.Contracts;

/// <summary>Summary of an actor's permission management capabilities across providers.</summary>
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
    /// <summary>Verifies that the current principal is authenticated and maps to an active, unlocked user.</summary>
    Task<(ClaimsPrincipal Actor, Guid ActorUserId)> RequireAuthenticatedActiveActorAsync(CancellationToken cancellationToken = default);

    /// <summary>Computes the actor's catalog visibility and manageable provider list.</summary>
    Task<ActorPermissionCapabilities> EvaluateActorCapabilitiesAsync(ClaimsPrincipal actor, Guid actorId, CancellationToken cancellationToken = default);

    /// <summary>Checks whether the actor may read permission assignments in the given company or branch scope.</summary>
    Task<bool> CanReadScopeAsync(ClaimsPrincipal actor, Guid actorId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);

    /// <summary>Checks whether the actor may update permission assignments in the given company or branch scope.</summary>
    Task<bool> CanUpdateScopeAsync(ClaimsPrincipal actor, Guid actorId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default);
}
