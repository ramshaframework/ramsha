using System.Security.Claims;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;
using Ramsha.Security.Claims;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.Organization.Settings;

/// <summary>
/// Shared target checks for discovery and mutations. Access is not a permission grant.
/// </summary>
public sealed class OrganizationSettingsAccess(
    IPrincipalAccessor principal,
    IPermissionChecker permissions,
    IPermissionStore grants,
    IOrganizationScopeAccessValidator access,
    ICurrentOrganization current)
{
    /// <summary>Extracts and validates the single authenticated user identifier from the current principal.</summary>
    public (ClaimsPrincipal Principal, Guid Id) RequireActor()
    {
        var actor = principal.Principal;
        var identifiers = actor?.Identities.Where(x => x.IsAuthenticated).SelectMany(x => x.Claims)
            .Where(x => x.Type == RamshaClaimsTypes.UserId || x.Type == ClaimTypes.NameIdentifier || x.Type == "sub")
            .Select(x => x.Value).ToArray() ?? [];
        var ids = new HashSet<Guid>();
        foreach (var identifier in identifiers)
        {
            if (!Guid.TryParse(identifier, out var parsed) || parsed == Guid.Empty)
            {
                throw Unauthenticated();
            }

            ids.Add(parsed);
        }

        if (actor is null || ids.Count != 1)
        {
            throw Unauthenticated();
        }

        return (actor, ids.Single());
    }

    /// <summary>Checks whether the actor holds the global <c>ManageGlobal</c> settings permission directly on scope <c>U</c>.</summary>
    public Task<bool> IsGlobalManagerAsync(Guid actorId)
        // Only the exact global U capability; ambient scoped/R grants must not elevate G.
        // This grants no authority over another user's personal settings.
        => grants.IsAssignedAsync(SettingsManagementPermissions.ManageGlobal, "U", actorId.ToString("D"));

    /// <summary>Determines whether the actor can perform the requested operation on the target company or branch settings.</summary>
    public async Task<bool> CanManageAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        SettingManagementOperation operation,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (companyId == Guid.Empty || branchId == Guid.Empty)
        {
            return false;
        }

        var company = await access.GetCompanyAsync(companyId, cancellationToken);
        if (company is not { IsActive: true })
        {
            return false;
        }

        if (branchId is { } branch)
        {
            var row = await access.GetBranchAsync(companyId, branch, cancellationToken);
            if (row is not { IsActive: true } || row.CompanyId != companyId)
            {
                return false;
            }
        }

        // Preserve the ERP access model: company-scope access (including a selected-
        // branches company membership) is access, not a grant of settings authority.
        var hasAccess = branchId.HasValue
            ? await access.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken)
            : await access.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken) ||
                await access.HasScopeAccessAsync(actorId, companyId, null, cancellationToken);
        if (!hasAccess)
        {
            return false;
        }

        if (await IsGlobalManagerAsync(actorId))
        {
            return true;
        }

        var permission = operation switch
        {
            SettingManagementOperation.Write => SettingsManagementPermissions.Update,
            SettingManagementOperation.Reset => SettingsManagementPermissions.Reset,
            _ => SettingsManagementPermissions.Default
        };
        using var scope = current.Change(companyId, branchId);
        return await permissions.IsAssignedAsync(actor, permission);
    }

    /// <summary>Checks whether the actor has read access to at least one target for the given provider name.</summary>
    public async Task<bool> CanDiscoverAsync(string providerName, CancellationToken cancellationToken = default)
    {
        var (actor, id) = RequireActor();
        foreach (var company in await access.GetAccessibleCompaniesAsync(id, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (providerName == OrganizationSettingProviderNames.Company)
            {
                if (await CanManageAsync(actor, id, company.Id, null, SettingManagementOperation.Read, cancellationToken))
                {
                    return true;
                }
            }
            else
            {
                foreach (var branch in await access.GetAccessibleBranchesAsync(id, company.Id, cancellationToken))
                {
                    if (await CanManageAsync(actor, id, company.Id, branch.Id, SettingManagementOperation.Read, cancellationToken))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static RamshaErrorException Unauthenticated() => new RamshaErrorException(RamshaResultStatus.Unauthenticated)
        .WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.AuthenticationIsRequired);

    internal static RamshaErrorException Denied() => new RamshaErrorException(RamshaResultStatus.Forbidden)
        .WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.YouCannotManageThisSettingsTarget);
}
