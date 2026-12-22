using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Application;

/// <summary>
/// Coordinates existing access/assignment services. No second membership store or permission grants.
/// </summary>
public partial class CompanyMembershipService(
    IRepository<UserCompanyAccess> memberships,
    IRepository<UserBranchAccess> branchAccess,
    IRepository<GlobalOrganizationAccess> global,
    IRepository<RoleCompanyAssignment> companyRoles,
    IRepository<RoleBranchAssignment> branchRoles,
    IUserFinder<Guid> users,
    IOrganizationScopeAccessValidator access,
    IOrganizationAccessService accessService,
    IOrganizationRoleAssignmentService assignments,
    IOrganizationManagementAuthorizer authorizer,
    IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions,
    IEnumerable<IOrganizationChangeHandler>? changeHandlers = null)
    : OrganizationApplicationServiceBase(authorizer, work, revisions, changeHandlers), ICompanyMembershipService
{
    /// <inheritdoc />
    public virtual async Task AddAsync(Guid companyId, AddCompanyMemberInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var requestedBranches = (input.BranchIds ?? []).Distinct().ToArray();
        var branchAdd = input.BranchAccessMode == BranchAccessMode.SelectedBranches && requestedBranches.Length > 0;
        if (branchAdd)
        {
            foreach (var branch in requestedBranches)
            {
                await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId, branch);
            }
        }
        else
        {
            await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId);
        }

        var branches = await ValidateAccess(companyId, input.UserId, new(input.BranchAccessMode, input.BranchIds), cancellationToken);
        var requestedRoles = (input.Roles ?? []).ToArray();
        if (requestedRoles.Length > 100 || requestedRoles.Any(x => x is null || x.RoleId == Guid.Empty || x.BranchId == Guid.Empty) ||
            requestedRoles.Select(x => (x.RoleId, x.BranchId)).Distinct().Count() != requestedRoles.Length)
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidRoleAssignment);
        }

        foreach (var role in requestedRoles)
        {
            await Authorize(OrganizationPermissions.RoleAssignments.Manage, cancellationToken, companyId, role.BranchId);
        }

        await Mutate(async () =>
        {
            // Refuse split-database atomicity claims. The UoW guards every later enlistment too.
            work.Current!.RequireAtomicTransaction();
            var state = await ReadAccess(companyId, input.UserId, cancellationToken);
            var mode = state.Mode == BranchAccessMode.AllBranches || input.BranchAccessMode == BranchAccessMode.AllBranches
                ? BranchAccessMode.AllBranches
                : BranchAccessMode.SelectedBranches;
            var merged = mode == BranchAccessMode.AllBranches
                ? Array.Empty<Guid>()
                : state.BranchIds.Concat(branches).Distinct().ToArray();
            if (!state.HasGlobalAccess && requestedRoles.Any(x =>
                x.BranchId is null && mode != BranchAccessMode.AllBranches ||
                x.BranchId.HasValue && mode != BranchAccessMode.AllBranches && !merged.Contains(x.BranchId.Value)))
            {
                throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.TargetUserDoesNotHaveAccessToThisOrganizationScope);
            }

            if (branchAdd)
            {
                try
                {
                    await accessService.AddBranchAccessAsync(input.UserId, companyId, branches, cancellationToken);
                }
                catch (NotSupportedException)
                {
                    // Existing custom access services can retain their company-wide setter.
                    // Only callers authorized for the whole company may use that fallback.
                    await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId);
                    await accessService.SetCompanyAccessAsync(input.UserId, companyId, new(mode, merged), cancellationToken);
                }
            }
            else
            {
                await accessService.SetCompanyAccessAsync(input.UserId, companyId, new(mode, merged), cancellationToken);
            }

            // Role validation queries the database, not pending tracked access rows.
            // Save is a flush within this transaction, never an independent commit.
            await work.Current.SaveChangesAsync(cancellationToken);
            foreach (var role in requestedRoles)
            {
                var existing = role.BranchId.HasValue
                    ? (await branchRoles.ReadOnlyListAsync(
                        x => x.CompanyId == companyId && x.UserId == input.UserId && x.RoleId == role.RoleId && x.BranchId == role.BranchId.Value,
                        cancellationToken: cancellationToken))
                        .Select(x => (x.IsActive, x.ExpiresAtUtc)).ToArray()
                    : (await companyRoles.ReadOnlyListAsync(
                        x => x.CompanyId == companyId && x.UserId == input.UserId && x.RoleId == role.RoleId,
                        cancellationToken: cancellationToken))
                        .Select(x => (x.IsActive, x.ExpiresAtUtc)).ToArray();
                if (existing.Length > 0)
                {
                    // Retry does not silently reactivate or change expiry of an existing assignment.
                    if (existing.Any(x => !x.IsActive || x.ExpiresAtUtc <= DateTimeOffset.UtcNow))
                    {
                        throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ExistingRoleRequiresExplicitUpdate);
                    }

                    continue;
                }

                await assignments.CreateAsync(new(input.UserId, role.RoleId, companyId, role.BranchId, role.ExpiresAtUtc), cancellationToken);
            }

            return true;
        }, cancellationToken, input.UserId, companyId);
    }

    /// <inheritdoc />
    public virtual async Task RemoveAsync(Guid companyId, Guid userId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId);
        await Mutate(async () =>
        {
            work.Current!.RequireAtomicTransaction();
            // Do not delete role assignments, global organization access, or the Identity user.
            await accessService.RevokeCompanyAccessAsync(userId, companyId, cancellationToken);
            return true;
        }, cancellationToken, userId, companyId);
    }

    private async Task<Guid[]> ValidateAccess(Guid companyId, Guid userId, SetCompanyAccessRequest input, CancellationToken ct)
    {
        if (await users.FindAsync(userId, ct) is not { IsLockedOut: false })
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidOrLockedTargetUser);
        }

        if (!Enum.IsDefined(input.BranchAccessMode))
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranchAccessMode);
        }

        var ids = (input.BranchIds ?? []).Distinct().ToArray();
        if (ids.Length > 1000 || ids.Contains(Guid.Empty) || input.BranchAccessMode == BranchAccessMode.AllBranches && ids.Length > 0)
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranchSelection);
        }

        if (await access.GetCompanyAsync(companyId, ct) is not { IsActive: true })
        {
            throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ActiveCompanyWasNotFound);
        }

        foreach (var id in ids)
        {
            if (await access.GetBranchAsync(companyId, id, ct) is not { IsActive: true })
            {
                throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchIsInactiveOrBelongsToAnotherCompany);
            }
        }

        return ids;
    }

    private sealed record AccessState(BranchAccessMode? Mode, Guid[] BranchIds, bool HasGlobalAccess)
    {
        public string Version => OrganizationAccessVersion.ForCompany(Mode, HasGlobalAccess, BranchIds);
    }

    private async Task<AccessState> ReadAccess(Guid companyId, Guid userId, CancellationToken ct)
    {
        var member = await memberships.ReadOnlyAsync(x => x.CompanyId == companyId && x.UserId == userId, cancellationToken: ct);
        var selected = await branchAccess.ReadOnlyListAsync(x => x.CompanyId == companyId && x.UserId == userId, cancellationToken: ct);
        return new(
            member?.BranchAccessMode,
            selected.Select(x => x.BranchId).Distinct().ToArray(),
            await global.AnyAsync(x => x.UserId == userId, ct));
    }
}
