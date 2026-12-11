namespace Ramsha.Organization.Contracts;

public record OrganizationRoleAssignmentDto(Guid Id, Guid UserId, Guid RoleId, Guid CompanyId, Guid? BranchId, bool IsActive, DateTimeOffset? ExpiresAtUtc);
public record CreateOrganizationRoleAssignment(Guid UserId, Guid RoleId, Guid CompanyId, Guid? BranchId = null, DateTimeOffset? ExpiresAtUtc = null);
public record UpdateOrganizationRoleAssignment(bool IsActive, DateTimeOffset? ExpiresAtUtc);
public interface IOrganizationRoleAssignmentService
{
    Task<IReadOnlyList<OrganizationRoleAssignmentDto>> GetAsync(Guid userId, Guid companyId, Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<OrganizationRoleAssignmentDto> CreateAsync(CreateOrganizationRoleAssignment input, CancellationToken cancellationToken = default);
    Task<OrganizationRoleAssignmentDto> UpdateAsync(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Optional target-aware permission delegation and post-commit audit integration.</summary>
public interface IOrganizationRoleAssignmentPolicy
{
    Task AuthorizeWriteAsync(Guid targetUserId, Guid roleId, Guid companyId, Guid? branchId, bool activating, CancellationToken cancellationToken = default);
    Task OnCommittedAsync(string operation, OrganizationRoleAssignmentDto assignment, CancellationToken cancellationToken = default);
}

/// <summary>Separate live company/branch user-role memberships. Callers authorize the user and scope first.</summary>
public interface IOrganizationRoleAssignmentReader
{
    Task<IReadOnlyList<Guid>> FindCompanyRoleIdsAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> FindBranchRoleIdsAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default);
}
