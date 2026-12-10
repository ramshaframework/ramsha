using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Organization.Contracts;

[ResourceName("Organization")]
public sealed class OrganizationResource;

public static class OrganizationPermissions
{
    public const string GroupName = "organization";
    public static class Companies
    {
        public const string Default = "organization:companies";
        public const string Create = "organization:companies:create";
        public const string CreateBranch = "organization:companies:createBranch";
        public const string DeleteBranch = "organization:companies:deleteBranch";
        public const string SetMainBranch = "organization:companies:setMainBranch";
        public const string AssignGroup = "organization:companies:assignGroup";
    }
    public static class CompanyGroups
    {
        public const string Default = "organization:companyGroups";
        public const string Create = "organization:companyGroups:create";
        public const string Delete = "organization:companyGroups:delete";
    }
    public static class Access
    {
        public const string Default = "organization:access";
        public const string Manage = "organization:access:manage";
        public const string ManageGlobal = "organization:access:manageGlobal";
    }
    public static class RoleAssignments
    {
        public const string Default = "organization:roleAssignments";
        public const string Manage = "organization:roleAssignments:manage";
    }
}
[ExplicitRegistration]
public sealed class OrganizationPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<OrganizationResource>(key);
        context.Group(OrganizationPermissions.GroupName, group =>
        {
            group.DisplayName(L("Organization"));
            void Define(string name, params string[] children)
            {
                group.Permission(name).DisplayName(L(name)).WithProviders(["U"]).Children(builder =>
                {
                    foreach (var child in children) builder.Permission(child).DisplayName(L(child)).WithProviders(["U"]);
                });
            }
            Define(OrganizationPermissions.Companies.Default, OrganizationPermissions.Companies.Create,
                OrganizationPermissions.Companies.CreateBranch, OrganizationPermissions.Companies.DeleteBranch,
                OrganizationPermissions.Companies.SetMainBranch, OrganizationPermissions.Companies.AssignGroup);
            Define(OrganizationPermissions.CompanyGroups.Default, OrganizationPermissions.CompanyGroups.Create, OrganizationPermissions.CompanyGroups.Delete);
            Define(OrganizationPermissions.Access.Default, OrganizationPermissions.Access.Manage, OrganizationPermissions.Access.ManageGlobal);
            Define(OrganizationPermissions.RoleAssignments.Default, OrganizationPermissions.RoleAssignments.Manage);
        });
    }
}
