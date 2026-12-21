namespace Ramsha.Common.Domain;

/// <summary>
/// Live scoped user-role memberships, independent of Identity and permission grants.
/// The provider filters inactive/expired assignments. Callers authorize the user and scope
/// before querying. Does not grant organization access or imply global role membership.
/// </summary>
public interface IScopedRoleAssignmentReader
{
    /// <summary>Returns active role IDs assigned to <paramref name="userId"/> at company scope.</summary>
    Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Returns active role IDs assigned to <paramref name="userId"/> at branch scope.</summary>
    Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
}
