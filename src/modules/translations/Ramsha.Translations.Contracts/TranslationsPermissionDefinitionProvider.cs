using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Contracts;

public sealed class TranslationsPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaTranslationsUiResource>(key);
        context.Group(TranslationsPermissions.GroupName, group =>
        {
            group.DisplayName(L("translations.permissions"));
            group.Permission(TranslationsPermissions.Languages.Default).DisplayName(L(TranslationsPermissions.Languages.Default)).Children(children =>
            {
                children.Permission(TranslationsPermissions.Languages.Create).DisplayName(L(TranslationsPermissions.Languages.Create));
                children.Permission(TranslationsPermissions.Languages.Delete).DisplayName(L(TranslationsPermissions.Languages.Delete));
                children.Permission(TranslationsPermissions.Languages.Activate).DisplayName(L(TranslationsPermissions.Languages.Activate));
                children.Permission(TranslationsPermissions.Languages.Deactivate).DisplayName(L(TranslationsPermissions.Languages.Deactivate));
                children.Permission(TranslationsPermissions.Languages.SetDefault).DisplayName(L(TranslationsPermissions.Languages.SetDefault));
            });
            group.Permission(TranslationsPermissions.Texts.Default).DisplayName(L(TranslationsPermissions.Texts.Default)).Children(children =>
            {
                children.Permission(TranslationsPermissions.Texts.Update).DisplayName(L(TranslationsPermissions.Texts.Update));
                children.Permission(TranslationsPermissions.Texts.Restore).DisplayName(L(TranslationsPermissions.Texts.Restore));
            });
        });
    }
}
