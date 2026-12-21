namespace Ramsha.Common.Domain;

/// <summary>
/// No scoped roles without a scoped membership provider. Honors cancellation and never grants access.
/// </summary>
public sealed class DefaultScopedRoleAssignmentReader : IScopedRoleAssignmentReader
{
    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<Guid>>([]);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<Guid>>([]);
    }
}
