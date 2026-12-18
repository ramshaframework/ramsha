namespace Ramsha.Organization.Shared;

public static class OrganizationPermissions
{
    // Shared by definitions, endpoint gates and the target-aware application authorizer.
    public static readonly IReadOnlyList<string> CompanyProviders = Array.AsReadOnly(new[] { "U", "RC", "UC" });
    public static readonly IReadOnlyList<string> BranchProviders = Array.AsReadOnly(new[] { "U", "RC", "UC", "RCB", "UCB" });
    public static readonly IReadOnlyList<string> Delegatable = Array.AsReadOnly(new[]
    {
        Companies.Default, Companies.Update, Companies.CreateBranch, Companies.UpdateBranch,
        Companies.SetBranchActive, Companies.DeleteBranch, Companies.SetMainBranch,
        Access.Default, Access.Manage, RoleAssignments.Default, RoleAssignments.Manage
    });
    public static bool IsGlobalOnly(string name) => !Delegatable.Contains(name, StringComparer.Ordinal);
    public static IReadOnlyList<string> ProvidersFor(string name) => IsGlobalOnly(name) ? new[] { "U" }
        : name is Companies.Update or Companies.CreateBranch ? CompanyProviders : BranchProviders;

    public const string GroupName = "organization";
    public static class Companies
    {
        public const string Default = "organization:companies";
        public const string Create = "organization:companies:create";
        public const string Update = "organization:companies:update";
        public const string SetActive = "organization:companies:setActive";
        public const string UpdateBranch = "organization:companies:updateBranch";
        public const string SetBranchActive = "organization:companies:setBranchActive";
        public const string CreateBranch = "organization:companies:createBranch";
        public const string DeleteBranch = "organization:companies:deleteBranch";
        public const string SetMainBranch = "organization:companies:setMainBranch";
        public const string AssignGroup = "organization:companies:assignGroup";
    }
    public static class CompanyGroups
    {
        public const string Default = "organization:companyGroups";
        public const string Create = "organization:companyGroups:create";
        public const string Update = "organization:companyGroups:update";
        public const string SetActive = "organization:companyGroups:setActive";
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
