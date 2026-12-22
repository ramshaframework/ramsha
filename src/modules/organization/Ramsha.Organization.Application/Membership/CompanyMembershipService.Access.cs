using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Application;

public partial class CompanyMembershipService
{
    /// <inheritdoc />
    public virtual async Task<CompanyMemberAccessPreviewDto> PreviewAccessChangeAsync(
        Guid companyId,
        Guid userId,
        SetCompanyAccessRequest input,
        CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId);
        await Authorize(OrganizationPermissions.RoleAssignments.Default, cancellationToken, companyId);
        ArgumentNullException.ThrowIfNull(input);
        var selected = await ValidateAccess(companyId, userId, input, cancellationToken);
        var state = await ReadAccess(companyId, userId, cancellationToken);
        var affected = new List<Guid>();
        var reduces = state.Mode == BranchAccessMode.AllBranches && input.BranchAccessMode != BranchAccessMode.AllBranches ||
            state.Mode == BranchAccessMode.SelectedBranches && input.BranchAccessMode == BranchAccessMode.SelectedBranches &&
            state.BranchIds.Except(selected).Any();
        if (input.BranchAccessMode != BranchAccessMode.AllBranches)
        {
            var company = await companyRoles.ReadOnlyListAsync(x => x.CompanyId == companyId && x.UserId == userId, cancellationToken: cancellationToken);
            var branches = await branchRoles.ReadOnlyListAsync(x => x.CompanyId == companyId && x.UserId == userId && !selected.Contains(x.BranchId), cancellationToken: cancellationToken);
            affected.AddRange(company.Select(x => x.Id));
            affected.AddRange(branches.Select(x => x.Id));
        }

        // Conservative impact list, not an effective-permissions calculation. Global access is reported separately.
        return new(state.Version, state.HasGlobalAccess, reduces, affected);
    }

    /// <inheritdoc />
    public virtual async Task UpdateAccessAsync(
        Guid companyId,
        Guid userId,
        UpdateCompanyMemberAccessInput input,
        CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId);
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.ExpectedAccessVersion))
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.AccessPreviewIsRequired);
        }

        var selected = await ValidateAccess(companyId, userId, new(input.BranchAccessMode, input.BranchIds), cancellationToken);
        await Mutate(async () =>
        {
            work.Current!.RequireAtomicTransaction();
            var state = await ReadAccess(companyId, userId, cancellationToken);
            if (state.Version != input.ExpectedAccessVersion)
            {
                throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.MembershipAccessHasChanged);
            }

            await accessService.SetCompanyAccessAsync(userId, companyId, new(input.BranchAccessMode, selected), cancellationToken);
            return true;
        }, cancellationToken, userId, companyId);
    }
}
