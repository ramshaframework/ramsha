namespace Ramsha.Permissions.Contracts;

/// <summary>Reads only the authenticated caller's effective permissions for an explicit normalized scope.</summary>
public interface IEffectivePermissionsService
{
    /// <summary>Evaluates effective permissions for the current authenticated user in the requested scope.</summary>
    Task<RamshaResult<EffectivePermissionsSnapshotDto>> GetForCurrentUserAsync(
        EffectivePermissionsRequest? request = null,
        CancellationToken cancellationToken = default);
}
