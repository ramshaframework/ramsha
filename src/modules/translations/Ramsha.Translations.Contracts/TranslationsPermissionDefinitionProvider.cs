using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Contracts;

/// <summary>
/// Declares permissions for managing languages and dynamic translation texts.
/// </summary>
public sealed class TranslationsPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    /// <inheritdoc />
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaTranslationsUiResource>(key);
        context.Group(TranslationsPermissions.GroupName, group =>
        {
            group.DisplayName(L("translations.permissions"));
            group.Permission(TranslationsPermissions.Languages.Default).DisplayName(L(TranslationsPermissions.Languages.Default)).WithProviders(["U", "R"]).Children(children =>
            {
                children.Permission(TranslationsPermissions.Languages.Create).DisplayName(L(TranslationsPermissions.Languages.Create)).WithProviders(["U", "R"]);
                children.Permission(TranslationsPermissions.Languages.Delete).DisplayName(L(TranslationsPermissions.Languages.Delete)).WithProviders(["U", "R"]);
                children.Permission(TranslationsPermissions.Languages.Activate).DisplayName(L(TranslationsPermissions.Languages.Activate)).WithProviders(["U", "R"]);
                children.Permission(TranslationsPermissions.Languages.Deactivate).DisplayName(L(TranslationsPermissions.Languages.Deactivate)).WithProviders(["U", "R"]);
                children.Permission(TranslationsPermissions.Languages.SetDefault).DisplayName(L(TranslationsPermissions.Languages.SetDefault)).WithProviders(["U", "R"]);
            });
            group.Permission(TranslationsPermissions.Texts.Default).DisplayName(L(TranslationsPermissions.Texts.Default)).WithProviders(["U", "R"]).Children(children =>
            {
                children.Permission(TranslationsPermissions.Texts.Update).DisplayName(L(TranslationsPermissions.Texts.Update)).WithProviders(["U", "R"]);
                children.Permission(TranslationsPermissions.Texts.Restore).DisplayName(L(TranslationsPermissions.Texts.Restore)).WithProviders(["U", "R"]);
            });
        });
    }
}
