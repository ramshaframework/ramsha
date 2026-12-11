namespace Ramsha.Translations.Shared;

public static class TranslationsPermissions
{
    public const string GroupName = "translations";
    public static class Languages
    {
        public const string Default = "translations:languages";
        public const string Create = $"{Default}:create";
        public const string Delete = $"{Default}:delete";
        public const string Activate = $"{Default}:activate";
        public const string Deactivate = $"{Default}:deactivate";
        public const string SetDefault = $"{Default}:setDefault";
    }
    public static class Texts
    {
        public const string Default = "translations:texts";
        public const string Update = $"{Default}:update";
        public const string Restore = $"{Default}:restore";
    }
}
