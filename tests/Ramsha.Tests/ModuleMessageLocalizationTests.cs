using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Caching;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;
using Ramsha.Security.Claims;
using Ramsha.SettingsManagement.Api;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Shared;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;
using Ramsha.Translations.Shared;

namespace Ramsha.Tests;

public sealed class ModuleMessageLocalizationTests
{
    [Theory]
    [InlineData("en-US")]
    [InlineData("ar-YE")]
    public Task Actual_domain_and_authorization_errors_localize_without_changing_codes_or_statuses(string culture) => Task.Run(async () =>
    {
        await using var app = Host(); using var scope = app.Services.CreateScope();
        var localizer = scope.ServiceProvider.GetRequiredService<IRamshaErrorLocalizer>();
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            var ar = culture.StartsWith("ar");
            var permission = new PermissionManager(Mock.Of<IPermissionRepository>(), Mock.Of<IPermissionDefinitionManager>(),
                new PermissionProviderResolversManager(scope.ServiceProvider, Options.Create(new RamshaPermissionOptions())));
            var permissionError = (await permission.UpdateAsync("", "", [])).Error!;
            Assert.Equal(RamshaErrorsCodes.INVALID, permissionError.Code);
            Assert.Equal(ar ? "اسم المصدر ومفتاحه مطلوبان." : "Provider name and key are required.", localizer.Localize(permissionError).Message);
            var languageError = (await new LanguageManager(Mock.Of<ILanguageRepository>()).SetDefaultByCulture("not_a_culture!")).Error!;
            Assert.Equal(ar ? "رمز اللغة غير صالح." : "Invalid culture.", localizer.Localize(languageError).Message);
            var settingError = Assert.Throws<RamshaErrorException>(() => SettingProviderScope.Validate("", null));
            Assert.Equal(400, (int)settingError.Status);
            Assert.Equal(ar ? "نطاق مصدر الإعدادات غير صالح." : "Invalid settings provider scope.", localizer.Localize(settingError.ToResult()).Message);
            var organization = new OrganizationManagementAuthorizer(Mock.Of<IPrincipalAccessor>(), Mock.Of<IPermissionChecker>());
            var organizationError = await Assert.ThrowsAsync<RamshaErrorException>(() => organization.AuthorizeAsync(OrganizationPermissions.Access.Manage));
            Assert.Equal(401, (int)organizationError.Status);
            Assert.Equal(ar ? "يجب تسجيل الدخول." : "Authentication is required.", localizer.Localize(organizationError.ToResult()).Message);
            var identityError = Microsoft.AspNetCore.Identity.IdentityResult.Failed(new RamshaIdentityErrorDescriber().PasswordTooShort(8)).MapToRamshaError();
            var localized = localizer.Localize(identityError);
            Assert.Equal("PasswordTooShort", localized.Errors!.Single().Code);
            Assert.Equal(ar ? "يجب ألا تقل كلمة المرور عن 8 أحرف." : "Passwords must be at least 8 characters.", localized.Errors!.Single().Message);
            Assert.Null(permissionError.Message); // Reusable result remains culture-independent.
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    });

    [Fact]
    public async Task Resource_metadata_survives_generic_conversion_and_application_overrides_without_being_serialized()
    {
        var path = Path.Combine(Path.GetTempPath(), "ramsha-message-" + Guid.NewGuid()); Directory.CreateDirectory(path);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(path, "en.json"), JsonSerializer.Serialize(new Dictionary<string, string>
                { [PermissionsMessageKeys.DuplicatePermission] = "ERP duplicate {0}" }));
            await using var app = Host(services =>
            {
                services.Configure<RamshaLocalizationOptions>(o => o.Resources.Add<AppResource>().Extend<RamshaPermissionsResource>().SetPath(path));
                services.Configure<RamshaErrorLocalizationOptions>(o => o.ResourceType = typeof(AppResource));
            });
            var original = RamshaResults.Invalid("Existing:Code").WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.DuplicatePermission, "orders:read");
            RamshaResult<int> generic = original;
            Assert.Equal(original.LocalizationKey, generic.Error!.LocalizationKey);
            var previous = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
                var localized = app.Services.GetRequiredService<IRamshaErrorLocalizer>().Localize(generic.Error!);
                Assert.Equal("Existing:Code", localized.Code); Assert.Equal("ERP duplicate orders:read", localized.Message);
                Assert.Equal("explicit", app.Services.GetRequiredService<IRamshaErrorLocalizer>().Localize(original with { Message = "explicit" }).Message);
                var json = JsonSerializer.Serialize(generic);
                Assert.DoesNotContain("Localization", json); Assert.DoesNotContain("ResourceType", json); Assert.DoesNotContain("orders:read", json);
            }
            finally { CultureInfo.CurrentUICulture = previous; }
        }
        finally { Directory.Delete(path, true); }
    }

    [Fact]
    public void Settings_exception_filter_uses_message_metadata_instead_of_exception_Message()
    {
        using var app = Host(); var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
            var error = Assert.Throws<RamshaErrorException>(() => SettingProviderScope.Validate("", null));
            var http = new DefaultHttpContext { RequestServices = app.Services };
            var context = new ExceptionContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), []) { Exception = error };
            new SettingsApiExceptionFilter().OnException(context);
            var response = Assert.IsType<ObjectResult>(context.Result); Assert.Equal(400, response.StatusCode);
            Assert.Equal("نطاق مصدر الإعدادات غير صالح.", JsonSerializer.SerializeToElement(response.Value).GetProperty("message").GetString());
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public void Permission_definitions_belong_to_Contracts_and_permission_names_to_Shared()
    {
        using var app = Host();
        Assert.Equal(typeof(PermissionsContractsModule).Assembly, typeof(PermissionManagementDefinitionProvider).Assembly);
        Assert.Equal(typeof(PermissionsSharedModule).Assembly, typeof(PermissionManagementPermissions).Assembly);
        var registered = app.Services.GetRequiredService<IOptions<RamshaPermissionOptions>>().Value.DefinitionProviders;
        Assert.Single(registered.Where(t => t == typeof(PermissionManagementDefinitionProvider)));
        var options = new PermissionManagementOptions();
        Assert.Equal(PermissionManagementPermissions.Default, options.PermissionName);
        Assert.Equal(PermissionManagementPermissions.Manage, options.ManagePermissionName);
        Assert.Equal(PermissionManagementPermissions.ManageGlobal, options.ManageGlobalPermissionName);
        Assert.Equal(PermissionManagementPermissions.ManageRoleAssignments, options.ManageRoleAssignmentsPermissionName);
        Assert.Equal(typeof(OrganizationSharedModule).Assembly, typeof(OrganizationPermissions).Assembly);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ar-YE")]
    public async Task Request_validation_and_entity_invariants_are_bilingual(string culture)
    {
        await using var app = Host(); var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            var ar = culture.StartsWith("ar");
            var input = new Ramsha.Identity.Contracts.ChangeIdentityUserPasswordRequest();
            var context = new System.ComponentModel.DataAnnotations.ValidationContext(input, app.Services, null);
            var failures = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            Assert.False(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(input, context, failures, true));
            Assert.Contains(failures, r => r.ErrorMessage == (ar ? "الحقل OldPassword مطلوب." : "The field OldPassword is required."));
            var localizer = app.Services.GetRequiredService<IRamshaErrorLocalizer>();
            var entityError = Assert.Throws<RamshaErrorException>(() => new Ramsha.Organization.Domain.Company("", "Company"));
            Assert.Equal(RamshaResultStatus.Invalid, entityError.Status);
            Assert.Equal(ar ? "يجب أن يحتوي الرمز على عدد أحرف بين 1 و50." : "Code must contain 1–50 characters.", localizer.Localize(entityError.ToResult()).Message);
            var setting = Ramsha.Settings.SettingDefinition.Create<int>("Count");
            var settingError = Assert.Throws<RamshaErrorException>(() => Ramsha.Settings.SettingValues.Parse("invalid-secret-json", setting));
            Assert.Equal(ar ? "قيمة الإعداد 'Count' غير صالحة." : "Invalid value for setting 'Count'.", localizer.Localize(settingError.ToResult()).Message);
            Assert.DoesNotContain("invalid-secret-json", JsonSerializer.Serialize(localizer.Localize(settingError.ToResult())));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    private static WebApplication Host(Action<IServiceCollection>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddModule<PermissionsContractsModule>().AddModule<OrganizationContractsModule>()
            .AddModule<IdentityContractsModule>().AddModule<TranslationsContractsModule>().AddModule<SettingsManagementContractsModule>());
        builder.Services.AddRamshaResultLocalization();
        var cache = new Mock<IRamshaCache>();
        cache.Setup(c => c.GetOrCreateAsync(It.IsAny<string>(), It.IsAny<Func<CancellationToken, ValueTask<Dictionary<string, string>>>>(),
                It.IsAny<RamshaCacheEntryOptions>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Func<CancellationToken, ValueTask<Dictionary<string, string>>> factory,
                RamshaCacheEntryOptions? _, IEnumerable<string>? _, CancellationToken ct) => factory(ct));
        builder.Services.AddSingleton(cache.Object); configure?.Invoke(builder.Services); return builder.Build();
    }
    [ResourceName("MessageTestApp")] private sealed class AppResource;
}
