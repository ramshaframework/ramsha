namespace Ramsha.Permissions.Contracts;

/// <summary>
/// Application service contract for discovering permission management targets and resolving canonical provider keys.
/// </summary>
public interface IPermissionTargetResolverService
{
    /// <summary>Returns selectable users, roles, and companies visible to the caller.</summary>
    Task<RamshaResult<PermissionTargetOptionsDto>> GetOptionsAsync(
        string? search,
        CancellationToken cancellationToken = default);

    /// <summary>Returns accessible branches belonging to <paramref name="companyId"/>.</summary>
    Task<RamshaResult<IReadOnlyList<PermissionTargetBranchOptionDto>>> GetBranchesAsync(
        Guid companyId,
        CancellationToken cancellationToken = default);

    /// <summary>Resolves metadata and the canonical provider key for the requested target.</summary>
    Task<RamshaResult<ResolvedPermissionTargetDto>> ResolveAsync(
        ResolvePermissionTargetRequest request,
        CancellationToken cancellationToken = default);
}
