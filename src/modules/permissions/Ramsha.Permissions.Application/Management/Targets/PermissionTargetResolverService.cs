using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using static Ramsha.RamshaResults;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Server-side target catalog and key resolver shared by permission management
/// and scoped role assignment interfaces. Guarantees the frontend NEVER fabricates
/// composite <c>UC</c>/<c>UCB</c> keys and NEVER trusts URL query parameters for
/// authorization, ownership, or display names.
/// </summary>
public sealed class PermissionTargetResolverService(
    IUserFinder<Guid> userFinder,
    IRoleFinder<Guid> roleFinder,
    IOrganizationScopeAccessValidator orgAccessValidator,
    ScopedPermissionEvaluationCache evaluationCache,
    IPermissionManagementAccess authorizer,
    IPermissionManagementAuthorizer managementAuthorizer,
    IPermissionPolicyAccessor? policyAccessor = null)
    : IPermissionTargetResolverService
{
    /// <inheritdoc />
    public async Task<RamshaResult<PermissionTargetOptionsDto>> GetOptionsAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        var (actor, actorId) = await authorizer.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
        if (!capabilities.CanReadCatalog)
        {
            return Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToAccessThePermissionsWorkspace);
        }

        var term = search?.Trim();
        var users = (await userFinder.SearchAsync(term, 200, cancellationToken))
            .Select(user => new PermissionTargetUserOptionDto(
                user.Id,
                user.UserName ?? user.Id.ToString(),
                user.Email,
                user.IsLockedOut))
            .ToArray();
        var roles = (await roleFinder.SearchAsync(term, 200, cancellationToken))
            .Select(role => new PermissionTargetRoleOptionDto(
                role.Id,
                role.Name ?? string.Empty,
                role.IsDefault,
                role.IsSystem))
            .ToArray();
        var accessibleCompanies = await orgAccessValidator.GetAccessibleCompaniesAsync(actorId, cancellationToken);
        var companyOptions = new List<PermissionTargetCompanyOptionDto>(accessibleCompanies.Count);
        foreach (var company in accessibleCompanies)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!capabilities.HasManageGlobal)
            {
                var hasAll = await evaluationCache.HasAllBranchesAccessAsync(actorId, company.Id, cancellationToken);
                var canReadCompany = hasAll && await authorizer.CanReadScopeAsync(actor, actorId, company.Id, null, cancellationToken);
                var canReadAnyBranch = canReadCompany;
                if (!canReadAnyBranch)
                {
                    var branches = await orgAccessValidator.GetAccessibleBranchesAsync(actorId, company.Id, cancellationToken);
                    foreach (var branch in branches)
                    {
                        if (await authorizer.CanReadScopeAsync(actor, actorId, company.Id, branch.Id, cancellationToken))
                        {
                            canReadAnyBranch = true;
                            break;
                        }
                    }
                }

                if (!canReadAnyBranch)
                {
                    continue;
                }

                var canManageAll = hasAll && await authorizer.CanUpdateScopeAsync(actor, actorId, company.Id, null, cancellationToken);
                companyOptions.Add(new PermissionTargetCompanyOptionDto(company.Id, company.Code, company.DisplayName, canManageAll));
            }
            else
            {
                companyOptions.Add(new PermissionTargetCompanyOptionDto(company.Id, company.Code, company.DisplayName, true));
            }
        }

        return new PermissionTargetOptionsDto(
            Users: users,
            Roles: roles,
            Companies: companyOptions,
            ManageableProviders: capabilities.ManageableProviders,
            HasGlobalPermissionManagement: capabilities.HasManageGlobal)
        {
            Policy = policyAccessor is null ? PermissionPolicySnapshot.Default : await policyAccessor.GetAsync()
        };
    }

    /// <inheritdoc />
    public async Task<RamshaResult<IReadOnlyList<PermissionTargetBranchOptionDto>>> GetBranchesAsync(
        Guid companyId,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
        {
            return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyIdIsRequired);
        }

        var (actor, actorId) = await authorizer.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
        if (!capabilities.CanReadCatalog)
        {
            return Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToViewBranchesForPermission);
        }

        var company = await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken);
        if (company is null || !company.IsActive)
        {
            return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyWasNotFoundOrIsInactive);
        }

        var branches = await orgAccessValidator.GetAccessibleBranchesAsync(actorId, companyId, cancellationToken);
        var result = new List<PermissionTargetBranchOptionDto>(branches.Count);
        foreach (var branch in branches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (capabilities.HasManageGlobal ||
                await authorizer.CanReadScopeAsync(actor, actorId, companyId, branch.Id, cancellationToken))
            {
                result.Add(new PermissionTargetBranchOptionDto(branch.Id, branch.CompanyId, branch.Code, branch.DisplayName));
            }
        }

        return RamshaResults.Success<IReadOnlyList<PermissionTargetBranchOptionDto>>(result);
    }

    /// <inheritdoc />
    public async Task<RamshaResult<ResolvedPermissionTargetDto>> ResolveAsync(
        ResolvePermissionTargetRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (actor, actorId) = await authorizer.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
        if (!capabilities.CanReadCatalog)
        {
            return Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToAccessThePermissionsWorkspace);
        }

        var policy = policyAccessor is null ? PermissionPolicySnapshot.Default : await policyAccessor.GetAsync();
        var provider = request.ProviderName?.Trim() ?? string.Empty;
        switch (provider)
        {
            case PermissionProviderNames.User:
            {
                if (!request.UserId.HasValue || request.UserId.Value == Guid.Empty)
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UserIdIsRequiredForProviderU);
                }

                var user = await userFinder.FindAsync(request.UserId.Value, cancellationToken);
                if (user is null)
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UserWasNotFound);
                }

                var key = ScopedPermissionKey.BuildUser(user.Id);
                await managementAuthorizer.AuthorizeAsync(
                    new(PermissionManagementOperation.ReadAssignments, PermissionProviderNames.User, key),
                    cancellationToken);
                return new ResolvedPermissionTargetDto(
                    ProviderName: PermissionProviderNames.User,
                    ProviderKey: key,
                    DisplayName: user.UserName ?? key,
                    SecondaryLabel: user.Email,
                    UserId: user.Id,
                    RoleId: null,
                    RoleName: null,
                    IsDefaultRole: null,
                    IsSystemRole: null,
                    IsTargetLockedOut: user.IsLockedOut,
                    HasTargetScopeMembership: null,
                    CompanyId: null,
                    CompanyCode: null,
                    CompanyName: null,
                    BranchId: null,
                    BranchCode: null,
                    BranchName: null,
                    IsAllBranches: false,
                    IsGlobalScope: true,
                    IsSharedRole: false,
                    CanRead: true,
                    CanUpdate: capabilities.HasManageGlobal && policy.CanManage(provider));
            }
            case PermissionProviderNames.Role:
            {
                RoleInfo<Guid>? role = null;
                if (request.RoleId.HasValue && request.RoleId.Value != Guid.Empty)
                {
                    role = await roleFinder.FindAsync(request.RoleId.Value, cancellationToken);
                }
                else if (!string.IsNullOrWhiteSpace(request.RoleName))
                {
                    var exactName = request.RoleName;
                    role = await roleFinder.FindByNameAsync(exactName, cancellationToken);
                }
                else
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.RoleIdPreferredOrRoleNameIsRequiredForProviderR);
                }

                if (role is null || string.IsNullOrWhiteSpace(role.Name))
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.RoleWasNotFound2);
                }

                // Resolve stable RoleId -> exact stored RoleName used as R ProviderKey.
                var key = ScopedPermissionKey.BuildRole(role.Name);
                await managementAuthorizer.AuthorizeAsync(
                    new(PermissionManagementOperation.ReadAssignments, PermissionProviderNames.Role, key),
                    cancellationToken);
                return new ResolvedPermissionTargetDto(
                    ProviderName: PermissionProviderNames.Role,
                    ProviderKey: key,
                    DisplayName: role.Name,
                    SecondaryLabel: role.Id.ToString("D"),
                    UserId: null,
                    RoleId: role.Id,
                    RoleName: role.Name,
                    IsDefaultRole: role.IsDefault,
                    IsSystemRole: role.IsSystem,
                    IsTargetLockedOut: null,
                    HasTargetScopeMembership: null,
                    CompanyId: null,
                    CompanyCode: null,
                    CompanyName: null,
                    BranchId: null,
                    BranchCode: null,
                    BranchName: null,
                    IsAllBranches: false,
                    IsGlobalScope: false,
                    IsSharedRole: true,
                    CanRead: true,
                    CanUpdate: capabilities.HasManageGlobal && policy.CanManage(provider));
            }
            case PermissionProviderNames.RoleCompany:
            case PermissionProviderNames.RoleCompanyBranch:
            {
                var branchRequired = provider == PermissionProviderNames.RoleCompanyBranch;
                if (request.CompanyId is not { } companyId || companyId == Guid.Empty ||
                    (branchRequired ? !request.BranchId.HasValue || request.BranchId == Guid.Empty : request.BranchId.HasValue))
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.RCRequiresACompanyRCBRequiresACompanyAndExact);
                }

                var role = request.RoleId is { } roleId && roleId != Guid.Empty
                    ? await roleFinder.FindAsync(roleId, cancellationToken)
                    : !string.IsNullOrWhiteSpace(request.RoleName) ? await roleFinder.FindByNameAsync(request.RoleName, cancellationToken) : null;
                if (role is not { Name: not null } || string.IsNullOrWhiteSpace(role.Name))
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.RoleWasNotFound2);
                }

                var company = await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken);
                if (company is not { IsActive: true })
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyWasNotFoundOrIsInactive);
                }

                var branch = branchRequired ? await orgAccessValidator.GetBranchAsync(companyId, request.BranchId!.Value, cancellationToken) : null;
                if (branchRequired && branch is not { IsActive: true })
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidBranchOrBranchOwnership);
                }

                var key = branchRequired
                    ? ScopedPermissionKey.BuildRoleCompanyBranch(role.Name, companyId, request.BranchId!.Value)
                    : ScopedPermissionKey.BuildRoleCompany(role.Name, companyId);
                await managementAuthorizer.AuthorizeAsync(new(PermissionManagementOperation.ReadAssignments, provider, key), cancellationToken);
                var canUpdate = policy.CanManage(provider) && await authorizer.CanUpdateScopeAsync(actor, actorId, companyId, request.BranchId, cancellationToken);
                return new ResolvedPermissionTargetDto(
                    provider,
                    key,
                    role.Name,
                    role.Id.ToString("D"),
                    null,
                    role.Id,
                    role.Name,
                    role.IsDefault,
                    role.IsSystem,
                    null,
                    null,
                    companyId,
                    company.Code,
                    company.DisplayName,
                    branch?.Id,
                    branch?.Code,
                    branch?.DisplayName,
                    !branchRequired,
                    false,
                    true,
                    true,
                    canUpdate);
            }
            case PermissionProviderNames.UserCompany:
            {
                if (!request.UserId.HasValue || request.UserId.Value == Guid.Empty)
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UserIdIsRequiredForProviderUC);
                }

                if (!request.CompanyId.HasValue || request.CompanyId.Value == Guid.Empty)
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyIdIsRequiredForProviderUC);
                }

                if (request.BranchId.HasValue)
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.BranchIdMustBeOmittedForProviderUCCompanyAndAll);
                }

                var user = await userFinder.FindAsync(request.UserId.Value, cancellationToken);
                if (user is null)
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UserWasNotFound);
                }

                var company = await orgAccessValidator.GetCompanyAsync(request.CompanyId.Value, cancellationToken);
                if (company is null || !company.IsActive)
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyWasNotFoundOrIsInactive);
                }

                var key = ScopedPermissionKey.BuildUserCompany(user.Id, company.Id);
                await managementAuthorizer.AuthorizeAsync(
                    new(PermissionManagementOperation.ReadAssignments, PermissionProviderNames.UserCompany, key),
                    cancellationToken);
                var canUpdate = policy.CanManage(provider) && await authorizer.CanUpdateScopeAsync(actor, actorId, company.Id, null, cancellationToken);
                var targetHasMembership = await evaluationCache.HasScopeAccessAsync(user.Id, company.Id, null, cancellationToken);
                return new ResolvedPermissionTargetDto(
                    ProviderName: PermissionProviderNames.UserCompany,
                    ProviderKey: key,
                    DisplayName: user.UserName ?? user.Id.ToString("D"),
                    SecondaryLabel: user.Email,
                    UserId: user.Id,
                    RoleId: null,
                    RoleName: null,
                    IsDefaultRole: null,
                    IsSystemRole: null,
                    IsTargetLockedOut: user.IsLockedOut,
                    HasTargetScopeMembership: targetHasMembership,
                    CompanyId: company.Id,
                    CompanyCode: company.Code,
                    CompanyName: company.DisplayName,
                    BranchId: null,
                    BranchCode: null,
                    BranchName: null,
                    IsAllBranches: true,
                    IsGlobalScope: false,
                    IsSharedRole: false,
                    CanRead: true,
                    CanUpdate: canUpdate);
            }
            case PermissionProviderNames.UserCompanyBranch:
            {
                if (!request.UserId.HasValue || request.UserId.Value == Guid.Empty)
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UserIdIsRequiredForProviderUCB);
                }

                if (!request.CompanyId.HasValue || request.CompanyId.Value == Guid.Empty)
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyIdIsRequiredForProviderUCB);
                }

                if (!request.BranchId.HasValue || request.BranchId.Value == Guid.Empty)
                {
                    return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.BranchIdIsRequiredForProviderUCB);
                }

                var user = await userFinder.FindAsync(request.UserId.Value, cancellationToken);
                if (user is null)
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UserWasNotFound);
                }

                var company = await orgAccessValidator.GetCompanyAsync(request.CompanyId.Value, cancellationToken);
                if (company is null || !company.IsActive)
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyWasNotFoundOrIsInactive);
                }

                var branch = await orgAccessValidator.GetBranchAsync(company.Id, request.BranchId.Value, cancellationToken);
                if (branch is null || !branch.IsActive)
                {
                    return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.BranchWasNotFoundIsInactiveOrDoesNotBelong);
                }

                var key = ScopedPermissionKey.BuildUserCompanyBranch(user.Id, company.Id, branch.Id);
                await managementAuthorizer.AuthorizeAsync(
                    new(PermissionManagementOperation.ReadAssignments, PermissionProviderNames.UserCompanyBranch, key),
                    cancellationToken);
                var canUpdate = policy.CanManage(provider) && await authorizer.CanUpdateScopeAsync(actor, actorId, company.Id, branch.Id, cancellationToken);
                var targetHasMembership = await evaluationCache.HasScopeAccessAsync(user.Id, company.Id, branch.Id, cancellationToken);

                return new ResolvedPermissionTargetDto(
                    ProviderName: PermissionProviderNames.UserCompanyBranch,
                    ProviderKey: key,
                    DisplayName: user.UserName ?? user.Id.ToString("D"),
                    SecondaryLabel: user.Email,
                    UserId: user.Id,
                    RoleId: null,
                    RoleName: null,
                    IsDefaultRole: null,
                    IsSystemRole: null,
                    IsTargetLockedOut: user.IsLockedOut,
                    HasTargetScopeMembership: targetHasMembership,
                    CompanyId: company.Id,
                    CompanyCode: company.Code,
                    CompanyName: company.DisplayName,
                    BranchId: branch.Id,
                    BranchCode: branch.Code,
                    BranchName: branch.DisplayName,
                    IsAllBranches: false,
                    IsGlobalScope: false,
                    IsSharedRole: false,
                    CanRead: true,
                    CanUpdate: canUpdate);
            }
            default:
                return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UnsupportedPermissionProvider, provider);
        }
    }
}
