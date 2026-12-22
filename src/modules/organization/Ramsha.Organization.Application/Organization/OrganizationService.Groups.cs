using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Application;

public partial class OrganizationService
{
    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<CompanyGroupDto>> GetGroupsAsync(CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Default, cancellationToken);
        return (await groups.ReadOnlyListAsync(cancellationToken)).OrderBy(x => x.Code).Select(Dto).ToArray();
    }

    /// <inheritdoc />
    public virtual async Task<CompanyGroupDto> CreateGroupAsync(CreateCompanyGroupInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Create, cancellationToken);
        return await Mutate(async () =>
        {
            var g = new CompanyGroup(input.Code, input.DisplayName);
            if (await groups.AnyAsync(x => x.Code == g.Code, cancellationToken))
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupCodeAlreadyExists);
            }

            await groups.AddAsync(g, cancellationToken: cancellationToken);
            return Dto(g);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task DeleteGroupAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Delete, cancellationToken);
        await Mutate(async () =>
        {
            var group = await groups.FindAsync(x => x.Id == id, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            if (await companies.AnyAsync(x => x.GroupId == id, cancellationToken))
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupIsInUse);
            }

            await groups.DeleteAsync(group, cancellationToken: cancellationToken);
            return true;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task<CompanyGroupDto> GetGroupAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Default, cancellationToken);
        var group = await groups.ReadOnlyAsync(x => x.Id == id, cancellationToken: cancellationToken)
            ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
        return Dto(group);
    }

    /// <inheritdoc />
    public virtual async Task<CompanyGroupDto> UpdateGroupAsync(Guid id, UpdateCompanyGroupInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.Update, cancellationToken);
        ArgumentNullException.ThrowIfNull(input);
        return await Mutate(async () =>
        {
            var group = await groups.FindAsync(x => x.Id == id, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            var code = input.Code?.Trim().ToUpperInvariant();
            if (await groups.AnyAsync(x => x.Id != id && x.Code == code, cancellationToken))
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupCodeAlreadyExists);
            }

            group.Update(input.Code, input.DisplayName);
            return Dto(group);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task<CompanyGroupDto> SetGroupActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.CompanyGroups.SetActive, cancellationToken);
        return await Mutate(async () =>
        {
            var group = await groups.FindAsync(x => x.Id == id, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyGroupWasNotFound);
            group.SetActive(isActive);
            return Dto(group);
        }, cancellationToken);
    }
}
