using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Contracts;

public static class CurrencyPermissions
{
    public const string GroupName = "currency";

    /// <summary>إدارة العملات وتعريفها.</summary>
    public static class Currencies
    {
        public const string Default = $"{GroupName}:currencies";
        public const string Update = $"{Default}:update";
        public const string Activate = $"{Default}:activate";
    }

    /// <summary>إعداد العملة الوظيفية (الأساسية) للشركة.</summary>
    public static class FunctionalCurrency
    {
        public const string Default = $"{GroupName}:functionalCurrency";
        public const string Manage = $"{Default}:manage";
    }

    /// <summary>أسعار الصرف ومصادرها.</summary>
    public static class ExchangeRates
    {
        public const string Default = $"{GroupName}:exchangeRates";
        public const string Create = $"{Default}:create";
        public const string ManageProviders = $"{Default}:manageProviders";
    }
}

public sealed class CurrencyPermissionsDefinition : IPermissionDefinitionProvider
{
    private static ILocalizableString L(string key) => LocalizableString.Create<RamshaCurrencyUiResource>(key);

    public void Define(IPermissionDefinitionContext context)
    {
        context.Group(CurrencyPermissions.GroupName, group =>
        {
            group
                .DisplayName(L("permissions.definitions.group.displayName"))
                .Description(L("permissions.definitions.group.description"));

            group.Permission(CurrencyPermissions.Currencies.Default)
                .DisplayName(L("permissions.definitions.currencies.displayName"))
                .Description(L("permissions.definitions.currencies.description"))
                .Children(children =>
                {
                    children.Permission(CurrencyPermissions.Currencies.Update)
                        .DisplayName(L("permissions.definitions.currencies.update.displayName"))
                        .Description(L("permissions.definitions.currencies.update.description"));
                    children.Permission(CurrencyPermissions.Currencies.Activate)
                        .DisplayName(L("permissions.definitions.currencies.activate.displayName"))
                        .Description(L("permissions.definitions.currencies.activate.description"));
                });

            group.Permission(CurrencyPermissions.FunctionalCurrency.Default)
                .DisplayName(L("permissions.definitions.functionalCurrency.displayName"))
                .Description(L("permissions.definitions.functionalCurrency.description"))
                .Children(children =>
                {
                    children.Permission(CurrencyPermissions.FunctionalCurrency.Manage)
                        .DisplayName(L("permissions.definitions.functionalCurrency.manage.displayName"))
                        .Description(L("permissions.definitions.functionalCurrency.manage.description"));
                });

            group.Permission(CurrencyPermissions.ExchangeRates.Default)
                .DisplayName(L("permissions.definitions.exchangeRates.displayName"))
                .Description(L("permissions.definitions.exchangeRates.description"))
                .Children(children =>
                {
                    children.Permission(CurrencyPermissions.ExchangeRates.Create)
                        .DisplayName(L("permissions.definitions.exchangeRates.create.displayName"))
                        .Description(L("permissions.definitions.exchangeRates.create.description"));
                    children.Permission(CurrencyPermissions.ExchangeRates.ManageProviders)
                        .DisplayName(L("permissions.definitions.exchangeRates.manageProviders.displayName"))
                        .Description(L("permissions.definitions.exchangeRates.manageProviders.description"));
                });
        });
    }
}
