using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Application;

public partial class OrganizationService
{
    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<CompanyDto>> GetCompaniesAsync(CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Default, cancellationToken);
        return (await companies.ReadOnlyListAsync(cancellationToken)).OrderBy(x => x.Code).Select(Dto).ToArray();
    }

    /// <inheritdoc />
    public virtual async Task<CompanyDetailDto> GetCompanyAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Default, cancellationToken, id);
        var c = await companies.ReadOnlyAsync(x => x.Id == id, cancellationToken: cancellationToken)
            ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
        var g = c.GroupId.HasValue ? await groups.ReadOnlyAsync(x => x.Id == c.GroupId, cancellationToken: cancellationToken) : null;
        var items = await branches.ReadOnlyListAsync(x => x.CompanyId == id, cancellationToken: cancellationToken);
        return new(c.Id, c.Code, c.DisplayName, c.IsActive, g is null ? null : Dto(g), items.OrderBy(x => x.Code).Select(Dto).ToList());
    }

    /// <inheritdoc />
    public virtual async Task<CompanyDto> CreateCompanyAsync(CreateCompanyInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Create, cancellationToken);
        ArgumentNullException.ThrowIfNull(input);
        return await Mutate(async () =>
        {
            var c = new Company(input.Code, input.DisplayName, input.GroupId);
            if (await companies.AnyAsync(x => x.Code == c.Code, cancellationToken))
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyCodeAlreadyExists);
            }

            if (c.GroupId.HasValue && !await groups.AnyAsync(x => x.Id == c.GroupId, cancellationToken))
            {
                throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            }

            await companies.AddAsync(c, cancellationToken: cancellationToken);
            var codes = new HashSet<string>(StringComparer.Ordinal);
            var mainTypes = new HashSet<BranchType>();
            foreach (var value in input.Branches ?? [])
            {
                var branch = new Branch(c.Id, value.Code, value.DisplayName, value.Type, value.IsMain);
                if (!codes.Add(branch.Code) || branch.IsMain && !mainTypes.Add(branch.Type))
                {
                    throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.DuplicateBranchCodeOrMainBranchType);
                }

                await branches.AddAsync(branch, cancellationToken: cancellationToken);
            }

            return Dto(c);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task AssignGroupAsync(Guid companyId, Guid groupId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.AssignGroup, cancellationToken, companyId);
        await Mutate(async () =>
        {
            var company = await companies.FindAsync(x => x.Id == companyId, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
            if (!await groups.AnyAsync(x => x.Id == groupId, cancellationToken))
            {
                throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            }

            company.AssignGroup(groupId);
            return true;
        }, cancellationToken, companyId: companyId);
    }

    /// <inheritdoc />
    public virtual async Task<CompanyDto> UpdateCompanyAsync(Guid id, UpdateCompanyInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Update, cancellationToken, id);
        ArgumentNullException.ThrowIfNull(input);
        return await Mutate(async () =>
        {
            var company = await companies.FindAsync(x => x.Id == id, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
            var code = input.Code?.Trim().ToUpperInvariant();
            if (await companies.AnyAsync(x => x.Id != id && x.Code == code, cancellationToken))
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyCodeAlreadyExists);
            }

            company.Update(input.Code, input.DisplayName);
            return Dto(company);
        }, cancellationToken, companyId: id);
    }

    /// <inheritdoc />
    public virtual async Task<CompanyDto> SetCompanyActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.SetActive, cancellationToken, id);
        return await Mutate(async () =>
        {
            var company = await companies.FindAsync(x => x.Id == id, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
            company.SetActive(isActive);
            return Dto(company);
        }, cancellationToken, companyId: id);
    }

    /// <inheritdoc />
    public virtual async Task RemoveGroupAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.AssignGroup, cancellationToken, companyId);
        await Mutate(async () =>
        {
            var company = await companies.FindAsync(x => x.Id == companyId, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
            company.RemoveGroup();
            return true;
        }, cancellationToken, companyId: companyId);
    }
}
