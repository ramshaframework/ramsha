namespace Ramsha.SettingsManagement.Shared;

/// <summary>
/// Localization keys for errors and messages emitted by settings management.
/// </summary>
public static class SettingsManagementMessageKeys
{
    /// <summary>Error key indicating an invalid effective settings inheritance context.</summary>
    public const string InvalidEffectiveSettingsContext = "SettingsManagement:Messages:InvalidEffectiveSettingsContext";

    /// <summary>Error key indicating a concurrent write conflict on a setting record.</summary>
    public const string AConcurrentSettingWriteConflictedReloadAndRetry = "SettingsManagement:Messages:AConcurrentSettingWriteConflictedReloadAndRetry";

    /// <summary>Error key indicating a user identifier is required.</summary>
    public const string AUserIdentifierIsRequired = "SettingsManagement:Messages:AUserIdentifierIsRequired";

    /// <summary>Error key indicating authentication is required.</summary>
    public const string AuthenticationIsRequired = "SettingsManagement:Messages:AuthenticationIsRequired";

    /// <summary>Error key indicating global settings do not accept a provider key.</summary>
    public const string GlobalSettingsDoNotAcceptAProviderKey = "SettingsManagement:Messages:GlobalSettingsDoNotAcceptAProviderKey";

    /// <summary>Error key indicating <c>includeChildren</c> requires a group name.</summary>
    public const string IncludeChildrenRequiresAGroupName = "SettingsManagement:Messages:IncludeChildrenRequiresAGroupName";

    /// <summary>Error key indicating an invalid setting group name.</summary>
    public const string InvalidSettingGroupName = "SettingsManagement:Messages:InvalidSettingGroupName";

    /// <summary>Error key indicating an invalid settings provider scope.</summary>
    public const string InvalidSettingsProviderScope = "SettingsManagement:Messages:InvalidSettingsProviderScope";

    /// <summary>Error key indicating the provider is not permitted for the setting.</summary>
    public const string ProviderIsNotAllowedForThisSetting = "SettingsManagement:Messages:ProviderIsNotAllowedForThisSetting";

    /// <summary>Error key indicating the requested setting definition was not found.</summary>
    public const string SettingDefinitionNotFound = "SettingsManagement:Messages:SettingDefinitionNotFound";

    /// <summary>Error key indicating the requested setting group was not found.</summary>
    public const string SettingGroupNotFound = "SettingsManagement:Messages:SettingGroupNotFound";

    /// <summary>Error key indicating an optimistic concurrency conflict on update.</summary>
    public const string TheSettingWasChangedByAnotherRequestReloadAndRetry = "SettingsManagement:Messages:TheSettingWasChangedByAnotherRequestReloadAndRetry";

    /// <summary>Error key indicating the setting cannot be edited by the user themselves.</summary>
    public const string ThisSettingIsNotSelfEditable = "SettingsManagement:Messages:ThisSettingIsNotSelfEditable";

    /// <summary>Error key indicating the requested management provider is unknown.</summary>
    public const string UnknownSettingManagementProvider = "SettingsManagement:Messages:UnknownSettingManagementProvider";

    /// <summary>Error key indicating the caller lacks permission to manage the target.</summary>
    public const string YouCannotManageThisSettingsTarget = "SettingsManagement:Messages:YouCannotManageThisSettingsTarget";
}
