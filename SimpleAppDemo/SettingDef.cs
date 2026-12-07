using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.Settings;
using Ramsha.Localization.Abstractions;
using SimpleAppDemo.Resources;
using SimpleAppDemo.SettingsDemo;

namespace SimpleAppDemo;

public class SettingDef : ISettingDefinitionProvider
{
    public void Define(ISettingDefinitionContext context)
    {
        context.Group("SettingsDemo", group =>
        {
            group.DisplayName(LocalizableString.Create<AppResource>("SettingsDemo:DisplayName")).Description(LocalizableString.Create<AppResource>("SettingsDemo:Description"));
            group.Setting(DemoSettings.Language, "ar").DisplayName(LocalizableString.Create<AppResource>("SettingsDemo:Language")).Description(LocalizableString.Create<AppResource>("SettingsDemo:LanguageDescription")).ExposeToClient().UserEditable();
            group.Setting(DemoSettings.PageSize, 25).ExposeToClient().UserEditable();
            group.Setting(DemoSettings.NotificationsEnabled, true).ExposeToClient().UserEditable();
            group.Setting(DemoSettings.Title, "Title from definition");
            group.Setting<string>(DemoSettings.ApiKey).Encrypt().Providers(["G"]);

            group.Group("SettingsDemo.Receipt", receipt =>
            {
                receipt.DisplayName(LocalizableString.Create<AppResource>("SettingsDemo:Receipt")).Description(LocalizableString.Create<AppResource>("SettingsDemo:ReceiptDescription"));
                receipt.Setting("Demo.Receipt.Prefix", "POS").UserEditable();
                receipt.Group("SettingsDemo.Receipt.Printing", printing =>
                {
                    printing.DisplayName(LocalizableString.Create<AppResource>("SettingsDemo:Printing"));
                    printing.Setting("Demo.Receipt.Printing.Copies", 1).UserEditable();
                });
            });
        });

        context.Group("MyGroup", g =>
        {
            g.DisplayName("Definition-only examples");
            g.Setting("TestOption", "default value !!").Providers(["M"]);
        });
    }
}
