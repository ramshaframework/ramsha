namespace Ramsha.SettingsManagement.Shared;

/// <summary>
/// Permission constants governing access to settings management operations.
/// </summary>
public static class SettingsManagementPermissions
{
    /// <summary>Root permission group name for settings management.</summary>
    public const string GroupName = "settingsManagement";

    /// <summary>View settings permission.</summary>
    public const string Default = "settings";

    /// <summary>Update settings permission.</summary>
    public const string Update = $"{Default}:update";

    /// <summary>Manage global settings permission.</summary>
    public const string ManageGlobal = $"{Default}:manageGlobal";

    /// <summary>Reset settings permission.</summary>
    public const string Reset = $"{Default}:reset";
}
