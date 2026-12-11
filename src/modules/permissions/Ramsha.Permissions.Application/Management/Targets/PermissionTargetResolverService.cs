using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Permissions.Domain;
using Ramsha;
using static Ramsha.RamshaResults;
using Ramsha.Common.Domain;
namespace Ramsha.Permissions.Application;
/// <summary>
/// Server-side target catalog and key resolver shared by permission management
/// and scoped role assignment interfaces. Guarantees the frontend NEVER fabricates
/// composite <c>UC</c>/<c>UCB</c> keys and NEVER trusts URL query parameters for
/// authorization, ownership, or display names.
/// </summary>
public sealed class PermissionTargetResolverService(
    IPermissionIdentityDirectory identityDirectory,
    IOrganizationScopeAccessValidator orgAccessValidator,
    ScopedPermissionEvaluationCache evaluationCache,
    WorkspacePermissionManagementAuthorizer authorizer)
    : IPermissionTargetResolverService
{
    public async Task<RamshaResult<PermissionTargetOptionsDto>> GetOptionsAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        var (actor, actorId) = await authorizer.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
        if (!capabilities.CanReadCatalog)
            return Forbidden(message: "You do not have permission to access the permissions workspace.");
        var term = search?.Trim();
        var users = (await identityDirectory.SearchUsersAsync(term, 200, cancellationToken))
            .Select(user => new PermissionTargetUserOptionDto(
                user.Id,
                user.UserName ?? user.Id.ToString(),
                user.Email,

                user.IsLockedOut))
            .ToArray();
        var roles = (await identityDirectory.SearchRolesAsync(term, 200, cancellationToken))
            .Select(role => new PermissionTargetRoleOptionDto(
                role.Id,
                role.Name ?? string.Empty,
                role.IsBase))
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
                    continue;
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
            HasGlobalPermissionManagement: capabilities.HasManageGlobal);
    }
    public async Task<RamshaResult<IReadOnlyList<PermissionTargetBranchOptionDto>>> GetBranchesAsync(
        Guid companyId,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            return Invalid(message: "Company id is required.");
        var (actor, actorId) = await authorizer.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
        if (!capabilities.CanReadCatalog)
            return Forbidden(message: "You do not have permission to view branches for permission management.");

        var company = await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken);
        if (company is null || !company.IsActive)
            return NotFound(message: "Company was not found or is inactive.");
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
    public async Task<RamshaResult<ResolvedPermissionTargetDto>> ResolveAsync(
        ResolvePermissionTargetRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (actor, actorId) = await authorizer.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
        if (!capabilities.CanReadCatalog)
            return Forbidden(message: "You do not have permission to access the permissions workspace.");
        var provider = request.ProviderName?.Trim() ?? string.Empty;
        switch (provider)
        {
            case PermissionProviderNames.User:
                {
                    if (!request.UserId.HasValue || request.UserId.Value == Guid.Empty)
                        return Invalid(message: "UserId is required for provider U.");
                    var user = await identityDirectory.FindUserAsync(request.UserId.Value, cancellationToken);
                    if (user is null)
                        return NotFound(message: "User was not found.");
                    var key = ScopedPermissionKey.BuildUser(user.Id);
                    await authorizer.AuthorizeAsync(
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
                        IsBaseRole: null,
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
                        CanUpdate: capabilities.HasManageGlobal);
                }
            case PermissionProviderNames.Role:
                {
                    PermissionIdentityRole? role = null;
                    if (request.RoleId.HasValue && request.RoleId.Value != Guid.Empty)
                    {
                        role = await identityDirectory.FindRoleByIdAsync(request.RoleId.Value, cancellationToken);
                    }
                    else if (!string.IsNullOrWhiteSpace(request.RoleName))
                    {
                        var exactName = request.RoleName;
                        role = await identityDirectory.FindRoleByNameAsync(exactName, cancellationToken);
                    }
                    else
                    {
                        return Invalid(message: "RoleId (preferred) or RoleName is required for provider R.");
                    }
                    if (role is null || string.IsNullOrWhiteSpace(role.Name))
                        return NotFound(message: "Role was not found.");
                    // Resolve stable RoleId -> exact stored RoleName used as R ProviderKey.
                    var key = ScopedPermissionKey.BuildRole(role.Name);
                    await authorizer.AuthorizeAsync(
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
                        IsBaseRole: role.IsBase,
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
                        CanUpdate: capabilities.HasManageGlobal);
                }
            case PermissionProviderNames.UserCompany:
                {
                    if (!request.UserId.HasValue || request.UserId.Value == Guid.Empty)
                        return Invalid(message: "UserId is required for provider UC.");
                    if (!request.CompanyId.HasValue || request.CompanyId.Value == Guid.Empty)
                        return Invalid(message: "CompanyId is required for provider UC.");
                    if (request.BranchId.HasValue)
                        return Invalid(message: "BranchId must be omitted for provider UC (company and all branches).");
                    var user = await identityDirectory.FindUserAsync(request.UserId.Value, cancellationToken);
                    if (user is null)

                        return NotFound(message: "User was not found.");
                    var company = await orgAccessValidator.GetCompanyAsync(request.CompanyId.Value, cancellationToken);
                    if (company is null || !company.IsActive)
                        return NotFound(message: "Company was not found or is inactive.");
                    var key = ScopedPermissionKey.BuildUserCompany(user.Id, company.Id);
                    await authorizer.AuthorizeAsync(
                        new(PermissionManagementOperation.ReadAssignments, PermissionProviderNames.UserCompany, key),
                        cancellationToken);
                    var canUpdate = await authorizer.CanUpdateScopeAsync(actor, actorId, company.Id, null, cancellationToken);
                    var targetHasMembership = await evaluationCache.HasScopeAccessAsync(user.Id, company.Id, null, cancellationToken);
                    return new ResolvedPermissionTargetDto(
                        ProviderName: PermissionProviderNames.UserCompany,
                        ProviderKey: key,
                        DisplayName: user.UserName ?? user.Id.ToString("D"),
                        SecondaryLabel: user.Email,
                        UserId: user.Id,
                        RoleId: null,
                        RoleName: null,
                        IsBaseRole: null,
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
                        return Invalid(message: "UserId is required for provider UCB.");
                    if (!request.CompanyId.HasValue || request.CompanyId.Value == Guid.Empty)
                        return Invalid(message: "CompanyId is required for provider UCB.");
                    if (!request.BranchId.HasValue || request.BranchId.Value == Guid.Empty)
                        return Invalid(message: "BranchId is required for provider UCB.");
                    var user = await identityDirectory.FindUserAsync(request.UserId.Value, cancellationToken);
                    if (user is null)
                        return NotFound(message: "User was not found.");
                    var company = await orgAccessValidator.GetCompanyAsync(request.CompanyId.Value, cancellationToken);
                    if (company is null || !company.IsActive)
                        return NotFound(message: "Company was not found or is inactive.");
                    var branch = await orgAccessValidator.GetBranchAsync(company.Id, request.BranchId.Value, cancellationToken);
                    if (branch is null || !branch.IsActive)
                        return NotFound(message: "Branch was not found, is inactive, or does not belong to the selected company.");
                    var key = ScopedPermissionKey.BuildUserCompanyBranch(user.Id, company.Id, branch.Id);
                    await authorizer.AuthorizeAsync(
                        new(PermissionManagementOperation.ReadAssignments, PermissionProviderNames.UserCompanyBranch, key),
                        cancellationToken);
                    var canUpdate = await authorizer.CanUpdateScopeAsync(actor, actorId, company.Id, branch.Id, cancellationToken);
                    var targetHasMembership = await evaluationCache.HasScopeAccessAsync(user.Id, company.Id, branch.Id, cancellationToken);

                    return new ResolvedPermissionTargetDto(
                        ProviderName: PermissionProviderNames.UserCompanyBranch,
                        ProviderKey: key,
                        DisplayName: user.UserName ?? user.Id.ToString("D"),
                        SecondaryLabel: user.Email,
                        UserId: user.Id,
                        RoleId: null,
                        RoleName: null,
                        IsBaseRole: null,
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
                return Invalid(message: $"Unsupported permission provider '{provider}'.");
        }
    }
}
