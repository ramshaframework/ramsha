namespace Ramsha.Organization.Shared;

public static class OrganizationPermissions
{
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
