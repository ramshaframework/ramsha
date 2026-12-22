using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.Organization.Settings;

/// <summary>
/// Explicit target inheritance. Never uses or changes ICurrentOrganization.
/// </summary>
public sealed class OrganizationSettingEffectiveScopeProvider(
    OrganizationSettingsAccess access,
    IOrganizationScopeAccessValidator organizations,
    ISettingManagementAuthorizer authorizer) : ISettingEffectiveScopeProvider
{
    /// <inheritdoc />
    public bool Supports(string providerName) => providerName is "U" or
        OrganizationSettingProviderNames.Company or OrganizationSettingProviderNames.Branch;

    /// <inheritdoc />
    public async Task<IReadOnlyList<SettingEffectiveScope>> GetScopesAsync(
        string providerName,
        string providerKey,
        SettingEffectiveContext? context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (_, actorId) = access.RequireActor();
        await authorizer.AuthorizeAsync(new(SettingManagementOperation.Read, providerName, providerKey));
        if (providerName is OrganizationSettingProviderNames.Company or OrganizationSettingProviderNames.Branch)
        {
            if (context is not null)
            {
                throw InvalidContext();
            }

            return OrganizationChain(providerName, providerKey);
        }

        if (providerName != "U" || context is null)
        {
            throw InvalidContext();
        }

        if (context.ProviderName == "G" && string.IsNullOrEmpty(context.ProviderKey))
        {
            return [new("U", providerKey), new("G", string.Empty)];
        }

        if (context.ProviderName is not (OrganizationSettingProviderNames.Company or OrganizationSettingProviderNames.Branch))
        {
            throw InvalidContext();
        }

        var companyId = context.ProviderName == OrganizationSettingProviderNames.Company
            ? OrganizationSettingProviderKeys.ParseCompanyKey(context.ProviderKey)
            : OrganizationSettingProviderKeys.ParseBranchKey(context.ProviderKey).CompanyId;
        Guid? branchId = context.ProviderName == OrganizationSettingProviderNames.Branch
            ? OrganizationSettingProviderKeys.ParseBranchKey(context.ProviderKey).BranchId
            : null;
        var company = await organizations.GetCompanyAsync(companyId, cancellationToken);
        if (company is not { IsActive: true })
        {
            throw OrganizationSettingsAccess.Denied();
        }

        if (branchId is { } branch)
        {
            var row = await organizations.GetBranchAsync(companyId, branch, cancellationToken);
            if (row is not { IsActive: true } || row.CompanyId != companyId)
            {
                throw OrganizationSettingsAccess.Denied();
            }
        }

        // Personal effective reads require organizational scope access, not authority
        // to administer the organization's settings. Global managers do not bypass it.
        var hasAccess = branchId.HasValue
            ? await organizations.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken)
            : await organizations.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken) ||
                await organizations.HasScopeAccessAsync(actorId, companyId, null, cancellationToken);
        if (!hasAccess)
        {
            throw OrganizationSettingsAccess.Denied();
        }

        return new[] { new SettingEffectiveScope("U", providerKey) }
            .Concat(OrganizationChain(context.ProviderName, context.ProviderKey!)).ToArray();
    }

    private static IReadOnlyList<SettingEffectiveScope> OrganizationChain(string providerName, string key)
    {
        if (providerName == OrganizationSettingProviderNames.Company)
        {
            return [new(providerName, OrganizationSettingProviderKeys.NormalizeCompanyKey(key)), new("G", string.Empty)];
        }

        var (company, branch) = OrganizationSettingProviderKeys.ParseBranchKey(key);
        return
        [
            new(OrganizationSettingProviderNames.Branch, OrganizationSettingProviderKeys.BuildBranchKey(company, branch)),
            new(OrganizationSettingProviderNames.Company, OrganizationSettingProviderKeys.BuildCompanyKey(company)),
            new("G", string.Empty)
        ];
    }

    private static RamshaErrorException InvalidContext()
        => new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(
            SettingsManagementMessageKeys.InvalidEffectiveSettingsContext);
}
