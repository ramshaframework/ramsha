namespace Ramsha.Translations.Shared;

/// <summary>
/// Permission constants governing access to language and translation management operations.
/// </summary>
public static class TranslationsPermissions
{
    /// <summary>Root permission group name for translations.</summary>
    public const string GroupName = "translations";

    /// <summary>Permissions for language lifecycle operations.</summary>
    public static class Languages
    {
        /// <summary>View languages permission.</summary>
        public const string Default = "translations:languages";

        /// <summary>Create language permission.</summary>
        public const string Create = $"{Default}:create";

        /// <summary>Delete language permission.</summary>
        public const string Delete = $"{Default}:delete";

        /// <summary>Activate language permission.</summary>
        public const string Activate = $"{Default}:activate";

        /// <summary>Deactivate language permission.</summary>
        public const string Deactivate = $"{Default}:deactivate";

        /// <summary>Set default language permission.</summary>
        public const string SetDefault = $"{Default}:setDefault";
    }

    /// <summary>Permissions for editing and restoring translation texts.</summary>
    public static class Texts
    {
        /// <summary>View translation texts permission.</summary>
        public const string Default = "translations:texts";

        /// <summary>Update translation text permission.</summary>
        public const string Update = $"{Default}:update";

        /// <summary>Restore translation override permission.</summary>
        public const string Restore = $"{Default}:restore";
    }
}
