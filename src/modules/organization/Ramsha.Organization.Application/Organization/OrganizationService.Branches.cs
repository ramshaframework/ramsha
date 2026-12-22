using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Application;

public partial class OrganizationService
{
    /// <inheritdoc />
    public virtual async Task<BranchDto> CreateBranchAsync(Guid companyId, CreateBranchInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.CreateBranch, cancellationToken, companyId);
        return await Mutate(async () =>
        {
            if (!await companies.AnyAsync(x => x.Id == companyId && x.IsActive, cancellationToken))
            {
                throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ActiveCompanyWasNotFound);
            }

            var branch = new Branch(companyId, input.Code, input.DisplayName, input.Type, input.IsMain);
            if (await branches.AnyAsync(x => x.CompanyId == companyId && x.Code == branch.Code, cancellationToken))
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchCodeAlreadyExists);
            }

            if (branch.IsMain)
            {
                foreach (var old in await branches.GetListAsync(x => x.CompanyId == companyId && x.Type == branch.Type && x.IsMain, cancellationToken: cancellationToken))
                {
                    old.SetMain(false);
                }
            }

            await branches.AddAsync(branch, cancellationToken: cancellationToken);
            return Dto(branch);
        }, cancellationToken, companyId: companyId);
    }

    /// <inheritdoc />
    public virtual async Task SetMainBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.SetMainBranch, cancellationToken, companyId, branchId);
        await Mutate(async () =>
        {
            var branch = await branches.FindAsync(x => x.CompanyId == companyId && x.Id == branchId && x.IsActive, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ActiveBranchWasNotFound);
            var previous = await branches.GetListAsync(x => x.CompanyId == companyId && x.Type == branch.Type && x.IsMain, cancellationToken: cancellationToken);
            foreach (var old in previous.Where(x => x.Id != branchId))
            {
                await Authorize(OrganizationPermissions.Companies.SetMainBranch, cancellationToken, companyId, old.Id);
            }

            foreach (var old in previous)
            {
                old.SetMain(false);
            }

            branch.SetMain(true);
            return true;
        }, cancellationToken, companyId: companyId);
    }

    /// <inheritdoc />
    public virtual async Task DeleteBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.DeleteBranch, cancellationToken, companyId, branchId);
        await Mutate(async () =>
        {
            var branch = await branches.FindAsync(x => x.CompanyId == companyId && x.Id == branchId, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchWasNotFound);
            if (branch.IsMain)
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.SelectAnotherMainBranchBeforeDeletingThisOne);
            }

            await branches.DeleteAsync(branch, cancellationToken: cancellationToken);
            return true;
        }, cancellationToken, companyId: companyId);
    }

    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Default, cancellationToken, companyId);
        if (!await companies.AnyAsync(x => x.Id == companyId, cancellationToken))
        {
            throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
        }

        return (await branches.ReadOnlyListAsync(x => x.CompanyId == companyId, cancellationToken: cancellationToken))
            .OrderBy(x => x.Code).Select(Dto).ToArray();
    }

    /// <inheritdoc />
    public virtual async Task<BranchDto> GetBranchAsync(Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.Default, cancellationToken, companyId, branchId);
        var branch = await branches.ReadOnlyAsync(x => x.CompanyId == companyId && x.Id == branchId, cancellationToken: cancellationToken)
            ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchWasNotFound);
        return Dto(branch);
    }

    /// <inheritdoc />
    public virtual async Task<BranchDto> UpdateBranchAsync(Guid companyId, Guid branchId, UpdateBranchInput input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.UpdateBranch, cancellationToken, companyId, branchId);
        ArgumentNullException.ThrowIfNull(input);
        return await Mutate(async () =>
        {
            var branch = await branches.FindAsync(x => x.CompanyId == companyId && x.Id == branchId, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchWasNotFound);
            var code = input.Code?.Trim().ToUpperInvariant();
            if (await branches.AnyAsync(x => x.CompanyId == companyId && x.Id != branchId && x.Code == code, cancellationToken))
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchCodeAlreadyExists);
            }

            branch.Update(input.Code, input.DisplayName, input.Type);
            return Dto(branch);
        }, cancellationToken, companyId: companyId);
    }

    /// <inheritdoc />
    public virtual async Task<BranchDto> SetBranchActiveAsync(Guid companyId, Guid branchId, bool isActive, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Companies.SetBranchActive, cancellationToken, companyId, branchId);
        return await Mutate(async () =>
        {
            var branch = await branches.FindAsync(x => x.CompanyId == companyId && x.Id == branchId, cancellationToken: cancellationToken)
                ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchWasNotFound);
            if (!isActive && branch.IsMain)
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.SelectAnotherMainBranchBeforeChangingThisOne);
            }

            branch.SetActive(isActive);
            return Dto(branch);
        }, cancellationToken, companyId: companyId);
    }
}
