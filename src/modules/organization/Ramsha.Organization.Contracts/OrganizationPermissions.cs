using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Contracts;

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
