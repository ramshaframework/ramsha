
using Ramsha;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Files;
using Ramsha.Identity.Application;
using Ramsha.Identity.Domain;
using Ramsha.Localization;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Persistence;
using SimpleAppDemo;
using SimpleAppDemo.Identity;
using SimpleAppDemo.Resources;
using SimpleAppDemo.SettingsDemo;



var builder = WebApplication.CreateBuilder(args);

var ramsha = builder.Services.AddRamsha(ramsha =>
{
    ramsha
    .AddCaching()
    .AddIdentity()
    .AddAccount()
    .AddAccountApiAuth()
    .AddAccountWebAuth()
    .AddSettingsManagement()
    .AddPermissions()
    .AddEFPostgreSql()
    .AddTranslations();
    // .AddModule<DistributedMessagingModule>()



    ramsha.PrepareOptions<RamshaTypeReplacementOptions>(options =>
    {
        options.ReplaceIdentityEntities<AppUser, RamshaIdentityRole<int>, int>();
        options.ReplaceIdentityUserService<AppUserService>();
    });
});

// Do not rely on application-assembly discovery for demo definitions.
builder.Services.AddTransient<SettingDef>();
builder.Services.Configure<RamshaSettingsOptions>(options =>
{
    if (!options.DefinitionProviders.Contains(typeof(SettingDef)))
        options.DefinitionProviders.Add<SettingDef>();
});

builder.Services.Configure<RamshaPermissionOptions>(options =>
{
    options.DefinitionProviders.Add<PermissionDef>();
});

// builder.Services.ConfigureWolverine(options =>
// {
//     options.Discovery.IncludeAssembly(typeof(Program).Assembly);
// });

builder.Services.AddRamshaDbContext<AppDbContext>(options => options.AddDefaultRepositories(true));
// Keep settings experiments out of the application's existing Settings table.
if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("SettingsDemo:Enabled"))
    builder.Services.AddRamshaDbContext<DemoSettingsDbContext>(options =>
        options.ReplaceDbContext<ISettingsManagementDbContext>());

builder.Services.Configure<RamshaLocalizationOptions>(options =>
{
    options.Resources.Add<AppResource>()
    .ExposeToClient()
    .Extend<RamshaResource>()
    .SetPath("App");

    options.Resources.Add<AdditionalResource>()
    .ExposeToClient()
    .Extend<AppResource>().SetPath("Additional");

    options.SupportedLanguages = [new("ar", "ar"), new("en", "en")];

});

builder.Services.Configure<RamshaErrorLocalizationOptions>(options =>
{
    options.ResourceType = typeof(AppResource);
});

// Explicitly opt-in, Development only, with a developer-supplied random key.
builder.Services.AddSettingsDemoAuthentication(builder.Environment, builder.Configuration);

var app = builder.Build();

app.UseRamsha();


app.MapDelete("test", () =>
{

    return "this is test endpoint";
});





app.Run();

