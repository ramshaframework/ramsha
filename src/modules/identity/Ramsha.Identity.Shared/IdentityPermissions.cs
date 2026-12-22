namespace Ramsha.Identity.Shared;

/// <summary>
/// Permission name constants for identity user and role management.
/// </summary>
public static class IdentityPermissions
{
    /// <summary>Root permission group name for identity management.</summary>
    public const string GroupName = "identity";

    /// <summary>Permissions governing identity users.</summary>
    public static class Users
    {
        /// <summary>View identity users and their roles.</summary>
        public const string Default = "identity:users";

        /// <summary>Create identity users.</summary>
        public const string Create = $"{Default}:create";

        /// <summary>Update identity user profiles.</summary>
        public const string Update = $"{Default}:update";

        /// <summary>Delete identity users.</summary>
        public const string Delete = $"{Default}:delete";

        /// <summary>Assign or remove global roles on users.</summary>
        public const string ManageRoles = $"{Default}:manageRoles";

        /// <summary>Change user passwords with old password verification.</summary>
        public const string ChangePassword = $"{Default}:changePassword";

        /// <summary>Administratively set user passwords.</summary>
        public const string SetPassword = $"{Default}:setPassword";

        /// <summary>Update user email addresses.</summary>
        public const string SetEmail = $"{Default}:setEmail";

        /// <summary>Update usernames.</summary>
        public const string SetUserName = $"{Default}:setUserName";

        /// <summary>Lock out or unlock user accounts.</summary>
        public const string ManageLockout = $"{Default}:manageLockout";
    }

    /// <summary>Permissions governing identity roles.</summary>
    public static class Roles
    {
        /// <summary>View identity roles.</summary>
        public const string Default = "identity:roles";

        /// <summary>Create identity roles.</summary>
        public const string Create = $"{Default}:create";

        /// <summary>Update identity roles.</summary>
        public const string Update = $"{Default}:update";

        /// <summary>Delete non-system identity roles.</summary>
        public const string Delete = $"{Default}:delete";
    }
}
