using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;
using Ramsha.SettingsManagement.Contracts;

namespace Ramsha.Organization.Settings;

/// <summary>
/// Decorates the installed item-aware authorizer; never bypasses host restrictions.
/// </summary>
public sealed class OrganizationSettingManagementAuthorizer(
    OrganizationSettingsAccess access,
    ICurrentOrganization current,
    ISettingManagementAuthorizer fallback,
    bool isFrameworkDefault) : ISettingManagementAuthorizer
{
    /// <inheritdoc />
    public async Task<SettingManagementAccess> AuthorizeAsync(SettingManagementResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        var (actor, actorId) = access.RequireActor();
        if (!Enum.IsDefined(resource.Operation))
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid);
        }

        if (resource.ProviderName == "U")
        {
            // Personal settings never become an administration surface, even for a
            // global manager or when ordinary settings operation policies succeed.
            if (resource.Operation != SettingManagementOperation.DiscoverProvider)
            {
                var key = string.IsNullOrWhiteSpace(resource.ProviderKey) ? actorId.ToString("D") : resource.ProviderKey.Trim();
                if (!Guid.TryParse(key, out var target) || target != actorId)
                {
                    throw OrganizationSettingsAccess.Denied();
                }

                if (!string.IsNullOrWhiteSpace(resource.SettingName) && (resource.IsSecret || !resource.IsUserEditable))
                {
                    throw OrganizationSettingsAccess.Denied();
                }
            }

            using var personalScope = current.Change(null, null);
            // A custom host may narrow access, but cannot upgrade personal privileges.
            if (!isFrameworkDefault)
            {
                await fallback.AuthorizeAsync(resource);
            }

            return new(false);
        }

        if (resource.ProviderName is OrganizationSettingProviderNames.Company or OrganizationSettingProviderNames.Branch)
        {
            if (resource.Operation == SettingManagementOperation.DiscoverProvider)
            {
                if (!await access.CanDiscoverAsync(resource.ProviderName))
                {
                    throw OrganizationSettingsAccess.Denied();
                }

                return isFrameworkDefault ? new(true) : await fallback.AuthorizeAsync(resource);
            }

            var company = resource.ProviderName == OrganizationSettingProviderNames.Company
                ? OrganizationSettingProviderKeys.ParseCompanyKey(resource.ProviderKey)
                : OrganizationSettingProviderKeys.ParseBranchKey(resource.ProviderKey).CompanyId;
            Guid? branch = resource.ProviderName == OrganizationSettingProviderNames.Branch
                ? OrganizationSettingProviderKeys.ParseBranchKey(resource.ProviderKey).BranchId
                : null;
            if (!await access.CanManageAsync(actor, actorId, company, branch, resource.Operation))
            {
                throw OrganizationSettingsAccess.Denied();
            }

            // Preserve ordinary operation policies and host item restrictions in the
            // exact target context. Only the new global capability extends the default.
            using var scope = current.Change(company, branch);
            return isFrameworkDefault && await access.IsGlobalManagerAsync(actorId)
                ? new(true)
                : await fallback.AuthorizeAsync(resource);
        }

        // Non-organization targets must not acquire authority from arbitrary active-company headers.
        using var global = current.Change(null, null);
        if (resource.ProviderName == "G")
        {
            if (!await access.IsGlobalManagerAsync(actorId))
            {
                throw OrganizationSettingsAccess.Denied();
            }

            return isFrameworkDefault ? new(true) : await fallback.AuthorizeAsync(resource);
        }

        return await fallback.AuthorizeAsync(resource);
    }
}
