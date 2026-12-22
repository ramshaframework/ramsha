using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Organization.Permissions;

/// <summary>
/// Clear the caller's scoped membership evaluation and grant preload only after commit.
/// </summary>
public sealed class OrganizationPermissionCacheInvalidator(
    IPermissionEvaluationCacheInvalidator evaluation,
    IPermissionBatchPreloader preloader) : IOrganizationChangeHandler
{
    /// <inheritdoc />
    public Task OnChangedAsync(Guid? userId, Guid? companyId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        evaluation.Clear();
        preloader.Clear();
        return Task.CompletedTask;
    }
}
