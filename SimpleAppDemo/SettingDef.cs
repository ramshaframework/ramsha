using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.Settings;
using SimpleAppDemo.SettingsDemo;

namespace SimpleAppDemo;

public class SettingDef : ISettingDefinitionProvider
{
    public void Define(ISettingDefinitionContext context)
    {
        context.Group("SettingsDemo", group =>
        {
            group.DisplayName("Settings demo").Description("Typed module settings, scope overrides and an encrypted secret.");
            group.Setting(DemoSettings.Language, "ar").ExposeToClient().UserEditable();
            group.Setting(DemoSettings.PageSize, 25).ExposeToClient().UserEditable();
            group.Setting(DemoSettings.NotificationsEnabled, true).ExposeToClient().UserEditable();
            group.Setting(DemoSettings.Title, "Title from definition");
            group.Setting<string>(DemoSettings.ApiKey).Encrypt().Providers(["G"]);
        });

        context.Group("MyGroup", g =>
        {
            g.DisplayName("Definition-only examples");
            g.Setting("TestOption", "default value !!").Providers(["M"]);
        });
    }
}
