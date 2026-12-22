using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Application;

/// <summary>
/// Application service for searching shared role definitions and querying users assigned to them in an organization scope.
/// </summary>
public class CompanyRoleQueryService(
    IRoleFinder<Guid> roles,
    ICompanyMembershipQueryService members,
    IOrganizationScopeAccessValidator access,
    IOrganizationManagementAuthorizer authorizer) : ICompanyRoleQueryService
{
    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<CompanyRoleOptionDto>> SearchRolesAsync(
        Guid companyId,
        string? search = null,
        int take = 25,
        CancellationToken cancellationToken = default)
    {
        await authorizer.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Default, companyId, cancellationToken: cancellationToken);
        if (take is < 1 or > 100 || search?.Length > 250)
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid)
                .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidMembershipQuery);
        }

        if (await access.GetCompanyAsync(companyId, cancellationToken) is null)
        {
            throw new RamshaErrorException(RamshaResultStatus.NotFound)
                .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
        }

        return (await roles.SearchAsync(search?.Trim(), take, cancellationToken))
            .Select(role => new CompanyRoleOptionDto(role.Id, role.Name, role.IsDefault, role.IsSystem))
            .ToArray();
    }

    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<CompanyRoleOptionDto>> SearchRolesForBranchAsync(
        Guid companyId,
        Guid branchId,
        string? search = null,
        int take = 25,
        CancellationToken cancellationToken = default)
    {
        await authorizer.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Default, companyId, branchId, cancellationToken);
        if (take is < 1 or > 100 || search?.Length > 250)
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidMembershipQuery);
        }

        if (await access.GetBranchAsync(companyId, branchId, cancellationToken) is null)
        {
            throw new RamshaErrorException(RamshaResultStatus.NotFound).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchWasNotFound);
        }

        return (await roles.SearchAsync(search?.Trim(), take, cancellationToken))
            .Select(role => new CompanyRoleOptionDto(role.Id, role.Name, role.IsDefault, role.IsSystem)).ToArray();
    }

    /// <inheritdoc />
    public virtual Task<CompanyMemberPageDto> GetMembersAsync(
        Guid companyId,
        Guid roleId,
        Guid? branchId = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
        => members.GetMembersAsync(companyId, new(pageNumber, pageSize, RoleId: roleId, BranchId: branchId, IncludeUsersWithoutMembership: true), cancellationToken);
}
