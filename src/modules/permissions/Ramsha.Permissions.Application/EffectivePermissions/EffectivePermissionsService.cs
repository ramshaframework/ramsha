using System.Security.Claims;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;
using Ramsha.Security.Claims;
using static Ramsha.RamshaResults;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Evaluates the authenticated user's effective UI permissions for a requested or
/// explicit organization scope in a single batched round-trip.
/// <list type="bullet">
/// <item>Uses <see cref="IPermissionChecker.IsAssignedAsync(ClaimsPrincipal?, string)"/>
/// exclusively (never the unimplemented 1-parameter overload).</item>
/// <item>Does NOT require permission-management privileges — any authenticated active user
/// may read ONLY their own effective permissions.</item>
/// <item>Preloads stored grants once sequentially via <see cref="IPermissionBatchPreloader"/>
/// so checking all registered permissions issues at most a handful of sequential queries.</item>
/// <item>If a company/branch is requested that the user is NOT allowed to access, returns
/// <c>Forbidden</c> (fail-closed) rather than silently leaking or downgrading.</item>
/// </list>
/// </summary>
public sealed class EffectivePermissionsService(
    IPrincipalAccessor principalAccessor,
    IPermissionChecker permissionChecker,
    IRolePermissionKeyProvider roleKeys,
    IPermissionDefinitionManager definitionManager,
    ICurrentOrganization currentOrganization,
    ScopedPermissionEvaluationCache evaluationCache,
    IPermissionBatchPreloader batchPreloader,
    IPermissionRevisionReader revisionReader,
    IPermissionManagementAccess authorizer,
    IPermissionPolicyAccessor? policyAccessor = null)
    : IEffectivePermissionsService
{
    /// <inheritdoc />
    public async Task<RamshaResult<EffectivePermissionsSnapshotDto>> GetForCurrentUserAsync(
        EffectivePermissionsRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var principal = principalAccessor.Principal;
        if (!PrincipalUserIdHelper.TryGetAuthenticatedUserId(principal, out var userId))
        {
            return Unauthenticated().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.AuthenticationIsRequired);
        }

        if (!await evaluationCache.IsActiveUserAsync(userId, cancellationToken))
        {
            return Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.AccountIsInactiveOrLocked);
        }

        var companyId = request?.CompanyId;
        var branchId = request?.BranchId;

        if (branchId.HasValue && !companyId.HasValue)
        {
            return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.ACompanyMustBeSpecifiedWhenRequestingBranchScopedEffective);
        }

        if (companyId == Guid.Empty || branchId == Guid.Empty)
        {
            return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidOrganizationIdentifier);
        }

        if (companyId.HasValue)
        {
            var hasAccess = branchId.HasValue
                ? await evaluationCache.HasScopeAccessAsync(userId, companyId.Value, branchId, cancellationToken)
                : await evaluationCache.HasAllBranchesAccessAsync(userId, companyId.Value, cancellationToken);
            if (!hasAccess)
            {
                return Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHaveAccessToTheRequestedCompanyOr);
            }
        }

        // Collect all registered permission definitions without requiring admin catalog permissions.
        var allDefinitions = await definitionManager.GetPermissionsAsync();
        var declaredSet = new HashSet<string>(
            allDefinitions.Select(d => d.Name),
            StringComparer.Ordinal);
        IReadOnlyList<string> candidateNames;
        if (request?.Permissions is { Count: > 0 })
        {
            candidateNames = request.Permissions
                .Where(name => !string.IsNullOrWhiteSpace(name) && declaredSet.Contains(name))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }
        else
        {
            candidateNames = declaredSet.OrderBy(n => n, StringComparer.Ordinal).ToArray();
        }

        var scopeMode = !companyId.HasValue
            ? "global"
            : branchId.HasValue
                ? "branch"
                : "company";
        IReadOnlyList<string> effectiveRoles = [];
        var granted = new List<string>();
        using (currentOrganization.Change(companyId, branchId))
        {
            var preloadTargets = new List<(string ProviderName, string ProviderKey)>
            {
                (PermissionProviderNames.User, ScopedPermissionKey.BuildUser(userId))
            };
            // Also preload raw NameIdentifier string if its casing differs from lowercase canonical D format.
            var rawUserId = principal!.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? principal!.FindFirst("sub")?.Value;
            if (!string.IsNullOrEmpty(rawUserId) &&
                !string.Equals(rawUserId, ScopedPermissionKey.BuildUser(userId), StringComparison.Ordinal))
            {
                preloadTargets.Add((PermissionProviderNames.User, rawUserId));
            }

            if (companyId.HasValue)
            {
                preloadTargets.Add((PermissionProviderNames.UserCompany, ScopedPermissionKey.BuildUserCompany(userId, companyId.Value)));
                if (branchId.HasValue)
                {
                    preloadTargets.Add((
                        PermissionProviderNames.UserCompanyBranch,
                        ScopedPermissionKey.BuildUserCompanyBranch(userId, companyId.Value, branchId.Value)));
                }
            }

            var globalNames = await roleKeys.GetRoleKeysAsync(principal!);
            preloadTargets.AddRange(globalNames.Select(name => (PermissionProviderNames.Role, name)));
            var scopedTargets = companyId.HasValue
                ? await evaluationCache.GetScopedRoleTargetsAsync(userId, companyId.Value, branchId, cancellationToken)
                : [];
            preloadTargets.AddRange(scopedTargets);
            var scopedNames = scopedTargets.Select(target => target.ProviderName == PermissionProviderNames.RoleCompany
                ? ScopedPermissionKey.TryParseRoleCompany(target.ProviderKey, out var companyRole, out _) ? companyRole : ""
                : ScopedPermissionKey.TryParseRoleCompanyBranch(target.ProviderKey, out var branchRole, out _, out _) ? branchRole : "");
            effectiveRoles = globalNames.Concat(scopedNames).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal).ToArray();
            await batchPreloader.PreloadAsync(preloadTargets, cancellationToken);
            // Evaluate sequentially through the real Ramsha IPermissionChecker (always passing principal).
            foreach (var permissionName in candidateNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (await permissionChecker.IsAssignedAsync(principal, permissionName))
                {
                    granted.Add(permissionName);
                }
            }
        }

        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(principal!, userId, cancellationToken);
        var policy = policyAccessor is null ? PermissionPolicySnapshot.Default : await policyAccessor.GetAsync();
        var revision = await revisionReader.GetRevisionAsync(userId, companyId, cancellationToken);
        return new EffectivePermissionsSnapshotDto(
            UserId: ScopedPermissionKey.BuildUser(userId),
            CompanyId: companyId,
            BranchId: branchId,
            ScopeMode: scopeMode,
            Revision: $"{revision}:policy:{policy.Revision}",
            GeneratedAtUtc: DateTime.UtcNow,
            EvaluatedPermissions: candidateNames,
            GrantedPermissions: granted,
            EffectiveRoles: effectiveRoles,
            CanManagePermissions: capabilities.CanReadCatalog || capabilities.ManageableProviders.Count > 0,
            ManageableProviders: capabilities.ManageableProviders,
            DeclaredPermissions: declaredSet.OrderBy(n => n, StringComparer.Ordinal).ToArray())
        {
            Policy = policy
        };
    }
}
