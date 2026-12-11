using Ramsha.Organization.Shared;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.UnitOfWork.Abstractions;
namespace Ramsha.Organization.Application;

public class OrganizationService(IRepository<Company> companies, IRepository<CompanyGroup> groups,
    IRepository<Branch> branches, IOrganizationManagementAuthorizer authorizer, IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions, IEnumerable<IOrganizationChangeHandler>? changeHandlers = null) : OrganizationApplicationServiceBase(authorizer, work, revisions, changeHandlers), IOrganizationService
{
    private static CompanyDto Dto(Company c) => new(c.Id, c.Code, c.DisplayName, c.IsActive, c.GroupId);
    private static CompanyGroupDto Dto(CompanyGroup c) => new(c.Id, c.Code, c.DisplayName, c.IsActive);
    private static BranchDto Dto(Branch c) => new(c.Id, c.CompanyId, c.Code, c.DisplayName, c.Type, c.IsMain, c.IsActive);
    public virtual async Task<IReadOnlyList<CompanyDto>> GetCompaniesAsync(CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Default, cancellationToken);
        return (await companies.ReadOnlyListAsync(cancellationToken)).OrderBy(x => x.Code).Select(Dto).ToArray();
    }
    public virtual async Task<CompanyDetailDto> GetCompanyAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Default, cancellationToken, id);
        var c = await companies.ReadOnlyAsync(x => x.Id == id, cancellationToken: cancellationToken) ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
        var g = c.GroupId.HasValue ? await groups.ReadOnlyAsync(x => x.Id == c.GroupId, cancellationToken: cancellationToken) : null;
        var items = await branches.ReadOnlyListAsync(x => x.CompanyId == id, cancellationToken: cancellationToken);
        return new(c.Id, c.Code, c.DisplayName, c.IsActive, g is null ? null : Dto(g), items.OrderBy(x => x.Code).Select(Dto).ToList());
    }
    public virtual async Task<CompanyDto> CreateCompanyAsync(CreateCompanyInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Create, cancellationToken);
        ArgumentNullException.ThrowIfNull(input);
        return await Mutate(async () =>
        {
            var c = new Company(input.Code, input.DisplayName, input.GroupId);
            if (await companies.AnyAsync(x => x.Code == c.Code, cancellationToken)) throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyCodeAlreadyExists);
            if (c.GroupId.HasValue && !await groups.AnyAsync(x => x.Id == c.GroupId, cancellationToken)) throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            await companies.AddAsync(c, cancellationToken: cancellationToken);
            var codes = new HashSet<string>(StringComparer.Ordinal);
            var mainTypes = new HashSet<BranchType>();
            foreach (var value in input.Branches ?? [])
            {
                var branch = new Branch(c.Id, value.Code, value.DisplayName, value.Type, value.IsMain);
                if (!codes.Add(branch.Code) || branch.IsMain && !mainTypes.Add(branch.Type)) throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.DuplicateBranchCodeOrMainBranchType);
                await branches.AddAsync(branch, cancellationToken: cancellationToken);
            }
            return Dto(c);
        }, cancellationToken);
    }
    public virtual async Task<BranchDto> CreateBranchAsync(Guid companyId, CreateBranchInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.CreateBranch, cancellationToken, companyId);
        return await Mutate(async () =>
        {
            if (!await companies.AnyAsync(x => x.Id == companyId && x.IsActive, cancellationToken)) throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ActiveCompanyWasNotFound);
            var branch = new Branch(companyId, input.Code, input.DisplayName, input.Type, input.IsMain);
            if (await branches.AnyAsync(x => x.CompanyId == companyId && x.Code == branch.Code, cancellationToken)) throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchCodeAlreadyExists);
            if (branch.IsMain)
                foreach (var old in await branches.GetListAsync(x => x.CompanyId == companyId && x.Type == branch.Type && x.IsMain, cancellationToken: cancellationToken)) old.SetMain(false);
            await branches.AddAsync(branch, cancellationToken: cancellationToken);
            return Dto(branch);
        }, cancellationToken, companyId: companyId);
    }
    public virtual async Task SetMainBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.SetMainBranch, cancellationToken, companyId, branchId);
        await Mutate(async () =>
        {
            var branch = await branches.FindAsync(x => x.CompanyId == companyId && x.Id == branchId && x.IsActive, cancellationToken: cancellationToken) ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ActiveBranchWasNotFound);
            foreach (var old in await branches.GetListAsync(x => x.CompanyId == companyId && x.Type == branch.Type && x.IsMain, cancellationToken: cancellationToken)) old.SetMain(false);
            branch.SetMain(true); return true;
        }, cancellationToken, companyId: companyId);
    }
    public virtual async Task DeleteBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.DeleteBranch, cancellationToken, companyId, branchId);
        await Mutate(async () =>
        {
            var branch = await branches.FindAsync(x => x.CompanyId == companyId && x.Id == branchId, cancellationToken: cancellationToken) ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchWasNotFound);
            if (branch.IsMain) throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.SelectAnotherMainBranchBeforeDeletingThisOne);
            await branches.DeleteAsync(branch, cancellationToken: cancellationToken); return true;
        }, cancellationToken, companyId: companyId);
    }
    public virtual async Task AssignGroupAsync(Guid companyId, Guid groupId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.AssignGroup, cancellationToken, companyId);
        await Mutate(async () =>
        {
            var company = await companies.FindAsync(x => x.Id == companyId, cancellationToken: cancellationToken) ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
            if (!await groups.AnyAsync(x => x.Id == groupId, cancellationToken)) throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            company.AssignGroup(groupId); return true;
        }, cancellationToken, companyId: companyId);
    }
    public virtual async Task<IReadOnlyList<CompanyGroupDto>> GetGroupsAsync(CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Default, cancellationToken);
        return (await groups.ReadOnlyListAsync(cancellationToken)).OrderBy(x => x.Code).Select(Dto).ToArray();
    }
    public virtual async Task<CompanyGroupDto> CreateGroupAsync(CreateCompanyGroupInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Create, cancellationToken);
        return await Mutate(async () =>
        {
            var g = new CompanyGroup(input.Code, input.DisplayName);
            if (await groups.AnyAsync(x => x.Code == g.Code, cancellationToken)) throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupCodeAlreadyExists);
            await groups.AddAsync(g, cancellationToken: cancellationToken); return Dto(g);
        }, cancellationToken);
    }
    public virtual async Task DeleteGroupAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Delete, cancellationToken);
        await Mutate(async () =>
        {
            var group = await groups.FindAsync(x => x.Id == id, cancellationToken: cancellationToken) ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            if (await companies.AnyAsync(x => x.GroupId == id, cancellationToken)) throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupIsInUse);
            await groups.DeleteAsync(group, cancellationToken: cancellationToken); return true;
        }, cancellationToken);
    }
}
