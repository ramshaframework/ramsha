namespace Ramsha.Organization.Contracts;

/// <summary>DTO representing a company- or branch-scoped role assignment.</summary>
public record OrganizationRoleAssignmentDto(
    Guid Id,
    Guid UserId,
    Guid RoleId,
    Guid CompanyId,
    Guid? BranchId,
    bool IsActive,
    DateTimeOffset? ExpiresAtUtc);

/// <summary>Input payload for creating a scoped role assignment.</summary>
public record CreateOrganizationRoleAssignment(
    Guid UserId,
    Guid RoleId,
    Guid CompanyId,
    Guid? BranchId = null,
    DateTimeOffset? ExpiresAtUtc = null);

/// <summary>Input payload for updating the active state and expiration of a scoped role assignment.</summary>
public record UpdateOrganizationRoleAssignment(bool IsActive, DateTimeOffset? ExpiresAtUtc);

/// <summary>
/// Application service contract for querying, creating, updating, and deleting scoped role assignments.
/// </summary>
public interface IOrganizationRoleAssignmentService
{
    /// <summary>Returns a paged list of scoped role assignments matching the query filters.</summary>
    Task<PagedResultDto<OrganizationRoleAssignmentListItemDto>> QueryAsync(
        OrganizationRoleAssignmentQuery query,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Lists role assignments for a user in a company or branch scope.</summary>
    Task<IReadOnlyList<OrganizationRoleAssignmentDto>> GetAsync(
        Guid userId,
        Guid companyId,
        Guid? branchId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Creates a scoped role assignment.</summary>
    Task<OrganizationRoleAssignmentDto> CreateAsync(CreateOrganizationRoleAssignment input, CancellationToken cancellationToken = default);

    /// <summary>Updates a scoped role assignment.</summary>
    Task<OrganizationRoleAssignmentDto> UpdateAsync(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken cancellationToken = default);

    /// <summary>Deletes a scoped role assignment.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Optional target-aware permission delegation and post-commit audit integration.
/// </summary>
public interface IOrganizationRoleAssignmentPolicy
{
    /// <summary>Authorizes creating, modifying, or deleting a scoped role assignment.</summary>
    Task AuthorizeWriteAsync(
        Guid targetUserId,
        Guid roleId,
        Guid companyId,
        Guid? branchId,
        bool activating,
        CancellationToken cancellationToken = default);

    /// <summary>Invoked after a role assignment mutation commits.</summary>
    Task OnCommittedAsync(string operation, OrganizationRoleAssignmentDto assignment, CancellationToken cancellationToken = default);
}

/// <summary>Filter criteria for querying scoped role assignments.</summary>
public sealed record OrganizationRoleAssignmentQuery(
    Guid? UserId = null,
    Guid? CompanyId = null,
    Guid? BranchId = null,
    Guid? RoleId = null,
    bool IncludeBranchAssignments = true,
    bool? IsActive = null,
    bool IncludeExpired = true,
    int PageNumber = 1,
    int PageSize = 25);

/// <summary>Enriched role assignment row including user, role, company, and branch labels.</summary>
public sealed record OrganizationRoleAssignmentListItemDto(
    Guid Id,
    Guid UserId,
    string? UserName,
    string? UserEmail,
    Guid RoleId,
    string? RoleName,
    Guid CompanyId,
    string? CompanyCode,
    string? CompanyDisplayName,
    Guid? BranchId,
    string? BranchCode,
    string? BranchDisplayName,
    bool IsActive,
    DateTimeOffset? ExpiresAtUtc,
    bool IsEffective);
