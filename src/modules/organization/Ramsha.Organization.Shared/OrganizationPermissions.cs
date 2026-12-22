namespace Ramsha.Organization.Shared;

/// <summary>
/// Permission constants and provider eligibility rules for the organization module.
/// </summary>
public static class OrganizationPermissions
{
    /// <summary>Providers permitted for company-scoped permissions.</summary>
    // Shared by definitions, endpoint gates and the target-aware application authorizer.
    public static readonly IReadOnlyList<string> CompanyProviders = Array.AsReadOnly(new[] { "U", "RC", "UC" });

    /// <summary>Providers permitted for branch-scoped permissions.</summary>
    public static readonly IReadOnlyList<string> BranchProviders = Array.AsReadOnly(new[] { "U", "RC", "UC", "RCB", "UCB" });

    /// <summary>Permissions eligible for delegated company/branch administration.</summary>
    public static readonly IReadOnlyList<string> Delegatable = Array.AsReadOnly(new[]
    {
        Companies.Default,
        Companies.Update,
        Companies.CreateBranch,
        Companies.UpdateBranch,
        Companies.SetBranchActive,
        Companies.DeleteBranch,
        Companies.SetMainBranch,
        Access.Default,
        Access.Manage,
        RoleAssignments.Default,
        RoleAssignments.Manage
    });

    /// <summary>Returns <see langword="true"/> when <paramref name="name"/> may only be granted globally.</summary>
    public static bool IsGlobalOnly(string name) => !Delegatable.Contains(name, StringComparer.Ordinal);

    /// <summary>Returns allowed permission provider codes for <paramref name="name"/>.</summary>
    public static IReadOnlyList<string> ProvidersFor(string name)
        => IsGlobalOnly(name)
            ? new[] { "U" }
            : name is Companies.Update or Companies.CreateBranch ? CompanyProviders : BranchProviders;

    /// <summary>Root permission group name for organization features.</summary>
    public const string GroupName = "organization";

    /// <summary>Permissions governing companies and branches.</summary>
    public static class Companies
    {
        /// <summary>View companies and branches.</summary>
        public const string Default = "organization:companies";

        /// <summary>Create companies.</summary>
        public const string Create = "organization:companies:create";

        /// <summary>Update companies.</summary>
        public const string Update = "organization:companies:update";

        /// <summary>Activate or deactivate companies.</summary>
        public const string SetActive = "organization:companies:setActive";

        /// <summary>Update branches.</summary>
        public const string UpdateBranch = "organization:companies:updateBranch";

        /// <summary>Activate or deactivate branches.</summary>
        public const string SetBranchActive = "organization:companies:setBranchActive";

        /// <summary>Create branches.</summary>
        public const string CreateBranch = "organization:companies:createBranch";

        /// <summary>Delete branches.</summary>
        public const string DeleteBranch = "organization:companies:deleteBranch";

        /// <summary>Set the main branch for a branch type.</summary>
        public const string SetMainBranch = "organization:companies:setMainBranch";

        /// <summary>Assign or remove a company's group.</summary>
        public const string AssignGroup = "organization:companies:assignGroup";
    }

    /// <summary>Permissions governing company groups.</summary>
    public static class CompanyGroups
    {
        /// <summary>View company groups.</summary>
        public const string Default = "organization:companyGroups";

        /// <summary>Create company groups.</summary>
        public const string Create = "organization:companyGroups:create";

        /// <summary>Update company groups.</summary>
        public const string Update = "organization:companyGroups:update";

        /// <summary>Activate or deactivate company groups.</summary>
        public const string SetActive = "organization:companyGroups:setActive";

        /// <summary>Delete company groups.</summary>
        public const string Delete = "organization:companyGroups:delete";
    }

    /// <summary>Permissions governing global and scoped organization access grants.</summary>
    public static class Access
    {
        /// <summary>View organization access grants.</summary>
        public const string Default = "organization:access";

        /// <summary>Manage company and branch memberships.</summary>
        public const string Manage = "organization:access:manage";

        /// <summary>Manage global organization access.</summary>
        public const string ManageGlobal = "organization:access:manageGlobal";
    }

    /// <summary>Permissions governing scoped role assignments.</summary>
    public static class RoleAssignments
    {
        /// <summary>View scoped role assignments.</summary>
        public const string Default = "organization:roleAssignments";

        /// <summary>Create, update, and delete scoped role assignments.</summary>
        public const string Manage = "organization:roleAssignments:manage";
    }
}
