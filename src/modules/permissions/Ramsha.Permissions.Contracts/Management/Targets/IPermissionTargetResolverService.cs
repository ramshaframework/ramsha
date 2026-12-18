namespace Ramsha.Permissions.Contracts;

public interface IPermissionTargetResolverService
{
    Task<RamshaResult<PermissionTargetOptionsDto>> GetOptionsAsync(
        string? search,
        CancellationToken cancellationToken = default);
    Task<RamshaResult<IReadOnlyList<PermissionTargetBranchOptionDto>>> GetBranchesAsync(
        Guid companyId,
        CancellationToken cancellationToken = default);
    Task<RamshaResult<ResolvedPermissionTargetDto>> ResolveAsync(
        ResolvePermissionTargetRequest request,
        CancellationToken cancellationToken = default);
}
