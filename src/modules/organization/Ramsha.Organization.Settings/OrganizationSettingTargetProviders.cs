using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;
using Ramsha.SettingsManagement.Contracts;

namespace Ramsha.Organization.Settings;

/// <summary>
/// Discovers authorized company targets for the settings management UI.
/// </summary>
public sealed class CompanySettingTargetProvider(
    OrganizationSettingsAccess authorization,
    IOrganizationScopeAccessValidator access,
    ISettingManagementAuthorizer authorizer) : ISettingManagementTargetProvider
{
    /// <inheritdoc />
    public string ProviderName => OrganizationSettingProviderNames.Company;

    /// <inheritdoc />
    public async Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(
        SettingManagementTargetQuery query,
        CancellationToken cancellationToken = default)
    {
        var (_, actor) = authorization.RequireActor();
        OrganizationSettingTargetRules.ValidateOperation(query.Operation);
        var result = new List<SettingTargetOptionDto>();
        foreach (var company in await access.GetAccessibleCompaniesAsync(actor, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!company.IsActive || !OrganizationSettingTargetRules.Matches(query.Search, company.DisplayName, company.Code))
            {
                continue;
            }

            var key = OrganizationSettingProviderKeys.BuildCompanyKey(company.Id);
            if (await OrganizationSettingTargetRules.Allowed(authorizer, query.Operation, ProviderName, key))
            {
                result.Add(new(key, company.DisplayName, company.Code, company.Id));
            }
        }

        return result.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}

/// <summary>
/// Discovers authorized branch targets for the settings management UI.
/// </summary>
public sealed class BranchSettingTargetProvider(
    OrganizationSettingsAccess authorization,
    IOrganizationScopeAccessValidator access,
    ISettingManagementAuthorizer authorizer) : ISettingManagementTargetProvider
{
    /// <inheritdoc />
    public string ProviderName => OrganizationSettingProviderNames.Branch;

    /// <inheritdoc />
    public async Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(
        SettingManagementTargetQuery query,
        CancellationToken cancellationToken = default)
    {
        var (_, actor) = authorization.RequireActor();
        OrganizationSettingTargetRules.ValidateOperation(query.Operation);
        Guid? parent = string.IsNullOrWhiteSpace(query.ParentProviderKey)
            ? null
            : OrganizationSettingProviderKeys.ParseCompanyKey(query.ParentProviderKey);
        // Omitting the parent lists accessible branches across companies. Branch-only managers
        // need not first be allowed to edit the Company target to find their branch.
        var companies = await access.GetAccessibleCompaniesAsync(actor, cancellationToken);
        var result = new List<SettingTargetOptionDto>();
        foreach (var company in companies.Where(x => x.IsActive && (!parent.HasValue || x.Id == parent.Value)))
        {
            foreach (var branch in await access.GetAccessibleBranchesAsync(actor, company.Id, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!branch.IsActive || branch.CompanyId != company.Id ||
                    !OrganizationSettingTargetRules.Matches(query.Search, branch.DisplayName, branch.Code))
                {
                    continue;
                }

                var key = OrganizationSettingProviderKeys.BuildBranchKey(company.Id, branch.Id);
                if (await OrganizationSettingTargetRules.Allowed(authorizer, query.Operation, ProviderName, key))
                {
                    result.Add(new(key, branch.DisplayName, branch.Code, company.Id, branch.Id));
                }
            }
        }

        return result.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}

internal static class OrganizationSettingTargetRules
{
    internal static void ValidateOperation(SettingManagementOperation operation)
    {
        if (operation is not (SettingManagementOperation.Read or SettingManagementOperation.Write or SettingManagementOperation.Reset))
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid);
        }
    }

    internal static bool Matches(string? search, params string?[] values) => string.IsNullOrWhiteSpace(search) ||
        values.Any(x => x?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true);

    internal static async Task<bool> Allowed(
        ISettingManagementAuthorizer authorizer,
        SettingManagementOperation operation,
        string providerName,
        string key)
    {
        try
        {
            await authorizer.AuthorizeAsync(new(operation, providerName, key));
            return true;
        }
        catch (RamshaErrorException error) when (error.Status == RamshaResultStatus.Forbidden)
        {
            return false;
        }
    }
}
