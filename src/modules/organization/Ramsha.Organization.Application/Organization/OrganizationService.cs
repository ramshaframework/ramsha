using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Application;

/// <summary>
/// Application service managing companies, company groups, and branches.
/// </summary>
public partial class OrganizationService(
    IRepository<Company> companies,
    IRepository<CompanyGroup> groups,
    IRepository<Branch> branches,
    IOrganizationManagementAuthorizer authorizer,
    IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions,
    IEnumerable<IOrganizationChangeHandler>? changeHandlers = null)
    : OrganizationApplicationServiceBase(authorizer, work, revisions, changeHandlers), IOrganizationService
{
    private static CompanyDto Dto(Company c) => new(c.Id, c.Code, c.DisplayName, c.IsActive, c.GroupId);
    private static CompanyGroupDto Dto(CompanyGroup c) => new(c.Id, c.Code, c.DisplayName, c.IsActive);
    private static BranchDto Dto(Branch c) => new(c.Id, c.CompanyId, c.Code, c.DisplayName, c.Type, c.IsMain, c.IsActive);
}
