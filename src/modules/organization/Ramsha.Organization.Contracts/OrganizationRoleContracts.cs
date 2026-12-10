namespace Ramsha.Organization.Contracts;

public record OrganizationRoleInfo(Guid Id, string Name);
public record OrganizationRoleAssignmentDto(Guid Id, Guid UserId, Guid RoleId, Guid CompanyId, Guid? BranchId, bool IsActive, DateTimeOffset? ExpiresAtUtc);
public record CreateOrganizationRoleAssignment(Guid UserId, Guid RoleId, Guid CompanyId, Guid? BranchId = null, DateTimeOffset? ExpiresAtUtc = null);
public record UpdateOrganizationRoleAssignment(bool IsActive, DateTimeOffset? ExpiresAtUtc);
public interface IOrganizationRoleDirectory
{
    Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<OrganizationRoleInfo?> FindRoleAsync(Guid roleId, CancellationToken cancellationToken = default);
}
public interface IOrganizationRoleAssignmentService
{
    Task<IReadOnlyList<OrganizationRoleAssignmentDto>> GetAsync(Guid userId, Guid companyId, Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<OrganizationRoleAssignmentDto> CreateAsync(CreateOrganizationRoleAssignment input, CancellationToken cancellationToken = default);
    Task<OrganizationRoleAssignmentDto> UpdateAsync(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
