using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Contracts;

/// <summary>
/// Contract-facing aliases for integrations that must not reference the Shared permission assembly directly.
/// The canonical names remain in <see cref="OrganizationPermissions"/>.
/// </summary>
public static class OrganizationPermissionNames
{
    /// <summary>Reads scoped role assignments.</summary>
    public const string RoleAssignmentsDefault = OrganizationPermissions.RoleAssignments.Default;
    /// <summary>Manages scoped role assignments.</summary>
    public const string RoleAssignmentsManage = OrganizationPermissions.RoleAssignments.Manage;
    /// <summary>Creates companies.</summary>
    public const string CompaniesCreate = OrganizationPermissions.Companies.Create;
    /// <summary>Activates or deactivates companies.</summary>
    public const string CompaniesSetActive = OrganizationPermissions.Companies.SetActive;
    /// <summary>Assigns company groups.</summary>
    public const string CompaniesAssignGroup = OrganizationPermissions.Companies.AssignGroup;
    /// <summary>Manages global organization access.</summary>
    public const string AccessManageGlobal = OrganizationPermissions.Access.ManageGlobal;
    /// <summary>Reads company groups.</summary>
    public const string CompanyGroupsDefault = OrganizationPermissions.CompanyGroups.Default;
    /// <summary>Creates company groups.</summary>
    public const string CompanyGroupsCreate = OrganizationPermissions.CompanyGroups.Create;
    /// <summary>Updates company groups.</summary>
    public const string CompanyGroupsUpdate = OrganizationPermissions.CompanyGroups.Update;
    /// <summary>Activates or deactivates company groups.</summary>
    public const string CompanyGroupsSetActive = OrganizationPermissions.CompanyGroups.SetActive;
    /// <summary>Deletes company groups.</summary>
    public const string CompanyGroupsDelete = OrganizationPermissions.CompanyGroups.Delete;
}

/// <summary>
/// Declares organization management, access, and role assignment permissions.
/// </summary>
public sealed class OrganizationPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    /// <inheritdoc />
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaOrganizationUiResource>(key);
        context.Group(OrganizationPermissions.GroupName, group =>
        {
            group.DisplayName(L("Organization"));
            void Define(string name, params string[] children)
            {
                group.Permission(name).DisplayName(L(name)).WithProviders(OrganizationPermissions.ProvidersFor(name).ToArray()).Children(builder =>
                {
                    foreach (var child in children)
                    {
                        builder.Permission(child).DisplayName(L(child)).WithProviders(OrganizationPermissions.ProvidersFor(child).ToArray());
                    }
                });
            }

            Define(
                OrganizationPermissions.Companies.Default,
                OrganizationPermissions.Companies.Create,
                OrganizationPermissions.Companies.CreateBranch,
                OrganizationPermissions.Companies.DeleteBranch,
                OrganizationPermissions.Companies.SetMainBranch,
                OrganizationPermissions.Companies.AssignGroup,
                OrganizationPermissions.Companies.Update,
                OrganizationPermissions.Companies.SetActive,
                OrganizationPermissions.Companies.UpdateBranch,
                OrganizationPermissions.Companies.SetBranchActive);
            Define(
                OrganizationPermissions.CompanyGroups.Default,
                OrganizationPermissions.CompanyGroups.Create,
                OrganizationPermissions.CompanyGroups.Delete,
                OrganizationPermissions.CompanyGroups.Update,
                OrganizationPermissions.CompanyGroups.SetActive);
            Define(OrganizationPermissions.Access.Default, OrganizationPermissions.Access.Manage, OrganizationPermissions.Access.ManageGlobal);
            Define(OrganizationPermissions.RoleAssignments.Default, OrganizationPermissions.RoleAssignments.Manage);
        });
    }
}
