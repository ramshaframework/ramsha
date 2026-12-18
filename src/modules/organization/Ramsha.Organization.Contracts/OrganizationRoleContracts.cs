namespace Ramsha.Organization.Contracts;

public record OrganizationRoleAssignmentDto(Guid Id, Guid UserId, Guid RoleId, Guid CompanyId, Guid? BranchId, bool IsActive, DateTimeOffset? ExpiresAtUtc);
public record CreateOrganizationRoleAssignment(Guid UserId, Guid RoleId, Guid CompanyId, Guid? BranchId = null, DateTimeOffset? ExpiresAtUtc = null);
public record UpdateOrganizationRoleAssignment(bool IsActive, DateTimeOffset? ExpiresAtUtc);
public interface IOrganizationRoleAssignmentService
{
    Task<PagedResultDto<OrganizationRoleAssignmentListItemDto>> QueryAsync(OrganizationRoleAssignmentQuery query, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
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

public sealed record OrganizationRoleAssignmentQuery(Guid? UserId = null, Guid? CompanyId = null,
    Guid? BranchId = null, Guid? RoleId = null, bool IncludeBranchAssignments = true, bool? IsActive = null,
    bool IncludeExpired = true, int PageNumber = 1, int PageSize = 25);

public sealed record OrganizationRoleAssignmentListItemDto(Guid Id, Guid UserId, string? UserName, string? UserEmail,
    Guid RoleId, string? RoleName, Guid CompanyId, string? CompanyCode, string? CompanyDisplayName,
    Guid? BranchId, string? BranchCode, string? BranchDisplayName, bool IsActive,
    DateTimeOffset? ExpiresAtUtc, bool IsEffective);
