namespace Ramsha.Permissions.Contracts;

/// <summary>Reads only the authenticated caller's effective permissions for an explicit normalized scope.</summary>
public interface IEffectivePermissionsService
{
    Task<RamshaResult<EffectivePermissionsSnapshotDto>> GetForCurrentUserAsync(
        EffectivePermissionsRequest? request = null, CancellationToken cancellationToken = default);
}
