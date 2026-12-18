namespace Ramsha.SettingsManagement.Shared;

public static class SettingsManagementPermissions
{
    public const string GroupName = "settingsManagement";
    public const string Default = "settings";
    public const string Update = $"{Default}:update";
    public const string ManageGlobal = $"{Default}:manageGlobal";
    public const string Reset = $"{Default}:reset";
}
