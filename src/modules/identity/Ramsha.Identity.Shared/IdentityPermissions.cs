namespace Ramsha.Identity.Shared;

public static class IdentityPermissions
{
    public const string GroupName = "identity";
    public static class Users
    {
        public const string Default = "identity:users";
        public const string Create = $"{Default}:create";
        public const string Update = $"{Default}:update";
        public const string Delete = $"{Default}:delete";
        public const string ManageRoles = $"{Default}:manageRoles";
        public const string ChangePassword = $"{Default}:changePassword";
        public const string SetPassword = $"{Default}:setPassword";
        public const string SetEmail = $"{Default}:setEmail";
        public const string SetUserName = $"{Default}:setUserName";
        public const string ManageLockout = $"{Default}:manageLockout";
    }
    public static class Roles
    {
        public const string Default = "identity:roles";
        public const string Create = $"{Default}:create";
        public const string Update = $"{Default}:update";
        public const string Delete = $"{Default}:delete";
    }
}
