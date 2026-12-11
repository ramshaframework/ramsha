using Ramsha.Identity.Shared;
using Microsoft.AspNetCore.Builder;
using Ramsha.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Identity.AspNetCore;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    [Fact]
    public async Task Identity_modules_register_dynamic_managers_for_replaced_entity_types()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddIdentity()
            .AddModule<IdentityAspNetCoreModule>()
            .PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceIdentityEntities<PolicyAppUser, PolicyAppRole>()));
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var users = services.GetRequiredService<UserManager<PolicyAppUser>>();
        Assert.IsAssignableFrom<RamshaPolicyUserManager<PolicyAppUser>>(users);
        Assert.IsType<RamshaSignInManager<PolicyAppUser>>(services.GetRequiredService<SignInManager<PolicyAppUser>>());
        var definitions = await services.GetRequiredService<ISettingDefinitionStore>().GetAllAsync();
        Assert.Equal(14, definitions.Count(d => IdentitySettingNames.All.Contains(d.Name)));
        Assert.Contains(services.GetServices<ISettingValueValidator>(), v => v is IdentitySettingValueValidator);
        var policies = await services.GetRequiredService<IIdentityPolicyProvider>().GetAsync();
        Assert.Equal(4, policies.Password.RequiredLength);
    }

    public sealed class PolicyAppUser : RamshaIdentityUser { }
    public sealed class PolicyAppRole : RamshaIdentityRole { }

    private static Database IdentityDatabase(Dictionary<string, string?>? configuration = null)
    {
        var database = new Database(configuration, configure: services =>
        {
            services.AddIdentityCore<IdentityUser>(o =>
            {
                o.Password.RequiredLength = 4;
                o.Password.RequireDigit = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Tokens.PasswordResetTokenProvider = "reset-test";
                o.ClaimsIdentity.UserIdClaimType = "custom-id";
            });
            services.AddSingleton<PolicyUserStore>();
            services.AddScoped<IUserStore<IdentityUser>>(sp => sp.GetRequiredService<PolicyUserStore>());
            services.AddScoped<RamshaPolicyUserManager<IdentityUser>>();
            services.AddScoped<UserManager<IdentityUser>>(sp => sp.GetRequiredService<RamshaPolicyUserManager<IdentityUser>>());
            services.AddScoped<IIdentityPolicyProvider, IdentityPolicyProvider>();
            services.AddScoped<IdentityPolicyExecutor>();
            services.AddTransient<ISettingValueValidator, IdentitySettingValueValidator>();
        });
        var context = new SettingDefinitionContext();
        new IdentitySettingDefinitionProvider(database.Services.GetRequiredService<IOptions<IdentityOptions>>()).Define(context);
        database.Groups.AddRange(context.Groups.Values);
        database.Definitions.AddRange(context.Groups.Values.SelectMany(g => g.SettingDefinitions));
        return database;
    }

    [Fact]
    public async Task Identity_password_changes_affect_same_manager_create_add_change_reset_and_inheritance()
    {
        using var database = IdentityDatabase(new() { [IdentitySettingNames.Password.RequiredLength] = "5" });
        using var scope = database.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var original = manager.Options;
        Assert.Equal(4, original.Password.RequiredLength);
        Assert.False((await manager.CreateAsync(new("short"), "abcd")).Succeeded); // C beats M
        Assert.True((await manager.CreateAsync(new("initial"), "abcde")).Succeeded);
        await database.Manager.SetAsync(IdentitySettingNames.Password.RequiredLength, 8, "G", null);
        Assert.False((await manager.CreateAsync(new("changed"), "abcde")).Succeeded);
        var user = new IdentityUser("valid");
        Assert.True((await manager.CreateAsync(user, "abcdefgh")).Succeeded);
        Assert.False((await manager.ChangePasswordAsync(user, "abcdefgh", "abcde")).Succeeded);
        var withoutPassword = new IdentityUser("external");
        Assert.True((await manager.CreateAsync(withoutPassword)).Succeeded);
        Assert.False((await manager.AddPasswordAsync(withoutPassword, "abcde")).Succeeded);
        manager.RegisterTokenProvider("reset-test", new ValidPolicyTokenProvider());
        Assert.False((await manager.ResetPasswordAsync(user, "valid", "abcde")).Succeeded);
        await database.Manager.DeleteAsync(IdentitySettingNames.Password.RequiredLength, "G", null);
        Assert.True((await manager.ChangePasswordAsync(user, "abcdefgh", "abcde")).Succeeded);
        Assert.True((await manager.AddPasswordAsync(withoutPassword, "abcde")).Succeeded);
        Assert.True((await manager.ResetPasswordAsync(user, "valid", "edcba")).Succeeded);
        Assert.Same(original, manager.Options);
        Assert.Equal(4, original.Password.RequiredLength); // No singleton mutation
        var policy = await scope.ServiceProvider.GetRequiredService<IIdentityPolicyProvider>().GetAsync();
        Assert.Equal("reset-test", policy.Tokens.PasswordResetTokenProvider);
        Assert.Equal("custom-id", policy.ClaimsIdentity.UserIdClaimType);
    }

    [Fact]
    public async Task Administrative_password_replacement_uses_fresh_policy_without_removing_a_valid_old_password()
    {
        using var database = IdentityDatabase();
        using var scope = database.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<RamshaPolicyUserManager<IdentityUser>>();
        var user = new IdentityUser("replacement");
        Assert.True((await manager.CreateAsync(user, "abcdefgh")).Succeeded);
        var hash = user.PasswordHash; var stamp = user.SecurityStamp; var options = manager.Options;
        await database.Manager.SetAsync(IdentitySettingNames.Password.RequiredLength, 10, "G", null);
        Assert.False((await manager.SetPasswordAsync(user, "abcde")).Succeeded);
        Assert.Equal(hash, user.PasswordHash); Assert.Equal(stamp, user.SecurityStamp);
        Assert.True(await manager.CheckPasswordAsync(user, "abcdefgh"));
        Assert.True((await manager.SetPasswordAsync(user, "abcdefghij")).Succeeded);
        Assert.NotEqual(stamp, user.SecurityStamp);
        Assert.True(await manager.CheckPasswordAsync(user, "abcdefghij"));
        Assert.False(await manager.CheckPasswordAsync(user, "abcdefgh"));
        Assert.Same(options, manager.Options);
    }

    [Fact]
    public async Task Identity_lockout_and_confirmation_changes_affect_real_password_signin_without_restart()
    {
        using var database = IdentityDatabase();
        using var scope = database.Services.CreateScope();
        var services = scope.ServiceProvider;
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var user = new IdentityUser("signin");
        Assert.True((await users.CreateAsync(user, "abcd")).Succeeded);
        var signin = new RamshaSignInManager<IdentityUser>(users,
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            Mock.Of<IUserClaimsPrincipalFactory<IdentityUser>>(), services.GetRequiredService<IOptions<IdentityOptions>>(),
            NullLogger<SignInManager<IdentityUser>>.Instance, Mock.Of<IAuthenticationSchemeProvider>(),
            new DefaultUserConfirmation<IdentityUser>(), services.GetRequiredService<IdentityPolicyExecutor>());
        Assert.True((await signin.CheckPasswordSignInAsync(user, "abcd", true)).Succeeded);
        await database.Manager.SetAsync(IdentitySettingNames.SignIn.RequireConfirmedEmail, true, "G", null);
        Assert.True((await signin.CheckPasswordSignInAsync(user, "abcd", true)).IsNotAllowed);
        user.EmailConfirmed = true;
        Assert.True((await signin.CheckPasswordSignInAsync(user, "abcd", true)).Succeeded);
        await database.Manager.SetAsync(IdentitySettingNames.SignIn.RequireConfirmedPhoneNumber, true, "G", null);
        Assert.False(await signin.CanSignInAsync(user));
        user.PhoneNumberConfirmed = true;
        Assert.True(await signin.CanSignInAsync(user));
        await database.Manager.SetAsync(IdentitySettingNames.SignIn.RequireConfirmedAccount, true, "G", null);
        user.EmailConfirmed = false;
        Assert.False(await signin.CanSignInAsync(user));
        user.EmailConfirmed = true;
        await database.Manager.SetAsync(IdentitySettingNames.Lockout.MaxFailedAccessAttempts, 2, "G", null);
        await database.Manager.SetAsync(IdentitySettingNames.Lockout.DefaultLockoutMinutes, 3.0, "G", null);
        Assert.False((await signin.CheckPasswordSignInAsync(user, "wrong", true)).IsLockedOut);
        Assert.True((await signin.CheckPasswordSignInAsync(user, "wrong", true)).IsLockedOut);
        Assert.InRange(user.LockoutEnd!.Value, DateTimeOffset.UtcNow.AddMinutes(2.9), DateTimeOffset.UtcNow.AddMinutes(3.1));
        await database.Manager.SetAsync(IdentitySettingNames.Lockout.AllowedForNewUsers, false, "G", null);
        var newcomer = new IdentityUser("newcomer");
        Assert.True((await users.CreateAsync(newcomer, "abcd")).Succeeded);
        Assert.False(newcomer.LockoutEnabled);
        Assert.True(user.LockoutEnabled); // Existing per-user flags are not rewritten
    }

    [Fact]
    public async Task Identity_username_and_unique_email_validation_use_current_policy()
    {
        using var database = IdentityDatabase();
        using var scope = database.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.True((await manager.CreateAsync(new("alpha") { Email = "a@example.test" })).Succeeded);
        Assert.True((await manager.CreateAsync(new("beta") { Email = "a@example.test" })).Succeeded);
        await database.Manager.SetAsync(IdentitySettingNames.User.RequireUniqueEmail, true, "G", null);
        Assert.False((await manager.CreateAsync(new("gamma") { Email = "a@example.test" })).Succeeded);
        await database.Manager.SetAsync<string>(IdentitySettingNames.User.AllowedUserNameCharacters, "abc", "G", null);
        Assert.False((await manager.CreateAsync(new("z") { Email = "z@example.test" })).Succeeded);
        var user = new IdentityUser("abc") { Email = "c@example.test" };
        Assert.True((await manager.CreateAsync(user)).Succeeded);
        Assert.False((await manager.SetUserNameAsync(user, "def")).Succeeded);
        await database.Manager.SetAsync<string>(IdentitySettingNames.User.AllowedUserNameCharacters, "", "G", null);
        Assert.True((await manager.SetUserNameAsync(user, "def")).Succeeded);
    }

    [Theory]
    [InlineData(IdentitySettingNames.Password.RequiredLength, "0")]
    [InlineData(IdentitySettingNames.Password.RequiredLength, "1025")]
    [InlineData(IdentitySettingNames.Password.RequiredUniqueChars, "-1")]
    [InlineData(IdentitySettingNames.Lockout.MaxFailedAccessAttempts, "0")]
    [InlineData(IdentitySettingNames.Lockout.DefaultLockoutMinutes, "0")]
    [InlineData(IdentitySettingNames.Lockout.DefaultLockoutMinutes, "43201")]
    public async Task Identity_invalid_values_are_rejected_before_both_management_and_direct_store_writes(string name, string json)
    {
        using var database = IdentityDatabase();
        var definition = database.Definitions.Single(d => d.Name == name);
        await Error(400, () => database.Manager.SetAsync(name, json, "G", null));
        await Error(400, () => database.Store.SetAsync(definition, json, "G", null));
        Assert.False(await database.Store.HasValueAsync(definition, "G", null));
        await Error(400, () => database.Manager.SetAsync(name, "1", "U", "user"));
        await Error(400, () => database.Store.SetAsync(definition, "1", "U", "user"));
    }

    [Fact]
    public async Task Identity_catalog_is_global_private_localizable_and_keeps_bootstrap_defaults()
    {
        using var database = IdentityDatabase();
        var definitions = database.Definitions.Where(d => IdentitySettingNames.All.Contains(d.Name)).ToArray();
        Assert.Equal(14, definitions.Length);
        Assert.All(definitions, d =>
        {
            Assert.Equal(new[] { "G", "C", "M" }, d.Providers);
            Assert.False(d.IsUserEditable); Assert.False(d.IsVisibleToClients);
            Assert.NotNull(d.LocalizableDisplayName);
        });
        Assert.Equal(4, definitions.Single(d => d.Name == IdentitySettingNames.Password.RequiredLength).DefaultValue);
        var policies = database.Services.GetRequiredService<IIdentityPolicyProvider>();
        var first = await policies.GetAsync();
        await database.Manager.SetAsync(IdentitySettingNames.Password.RequireDigit, true, "G", null);
        var second = await policies.GetAsync();
        Assert.NotSame(first, second); Assert.NotSame(first.Password, second.Password);
        Assert.False(first.Password.RequireDigit); Assert.True(second.Password.RequireDigit);
        first.Password.RequiredLength = 999;
        Assert.Equal(4, (await policies.GetAsync()).Password.RequiredLength);
        var json = typeof(RamshaIdentityResource).Assembly.GetManifestResourceNames();
        Assert.Contains("Ramsha.Identity.Shared.Resources.Identity.ar.json", json);
        Assert.Contains("Ramsha.Identity.Shared.Resources.Identity.en.json", json);
    }

    [Fact]
    public async Task Identity_executor_reuses_nested_snapshot_but_isolates_concurrent_operations_and_recovers_after_failure()
    {
        var source = new Mock<IIdentityPolicyProvider>();
        source.Setup(p => p.GetAsync()).ReturnsAsync(() => new IdentityOptions());
        var executor = new IdentityPolicyExecutor(source.Object);
        var entered = new TaskCompletionSource<IdentityOptions>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = executor.RunAsync(async first =>
        {
            entered.SetResult(first);
            await release.Task;
            return await executor.RunAsync(nested => Task.FromResult(ReferenceEquals(first, nested)));
        });
        var snapshot = await entered.Task;
        await executor.RunAsync(other => { Assert.NotSame(snapshot, other); return Task.FromResult(true); });
        release.SetResult();
        Assert.True(await pending);
        source.Verify(p => p.GetAsync(), Times.Exactly(2));
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.RunAsync<bool>(_ => throw new InvalidOperationException()));
        await executor.RunAsync(_ => Task.FromResult(true));
        source.Verify(p => p.GetAsync(), Times.Exactly(4));
    }

    public sealed class ValidPolicyTokenProvider : IUserTwoFactorTokenProvider<IdentityUser>
    {
        public Task<string> GenerateAsync(string purpose, UserManager<IdentityUser> manager, IdentityUser user) => Task.FromResult("valid");
        public Task<bool> ValidateAsync(string purpose, string token, UserManager<IdentityUser> manager, IdentityUser user) => Task.FromResult(token == "valid");
        public Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<IdentityUser> manager, IdentityUser user) => Task.FromResult(false);
    }

    public sealed class PolicyUserStore : IUserPasswordStore<IdentityUser>, IUserEmailStore<IdentityUser>,
        IUserLockoutStore<IdentityUser>, IUserSecurityStampStore<IdentityUser>, IUserPhoneNumberStore<IdentityUser>
    {
        private readonly List<IdentityUser> users = [];
        public void Dispose() { }
        public Task<IdentityResult> CreateAsync(IdentityUser u, CancellationToken ct) { users.Add(u); return Task.FromResult(IdentityResult.Success); }
        public Task<IdentityResult> UpdateAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<IdentityResult> DeleteAsync(IdentityUser u, CancellationToken ct) { users.Remove(u); return Task.FromResult(IdentityResult.Success); }
        public Task<IdentityUser?> FindByIdAsync(string id, CancellationToken ct) => Task.FromResult(users.Find(u => u.Id == id));
        public Task<IdentityUser?> FindByNameAsync(string name, CancellationToken ct) => Task.FromResult(users.Find(u => u.NormalizedUserName == name));
        public Task<string> GetUserIdAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.Id);
        public Task<string?> GetUserNameAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.UserName);
        public Task SetUserNameAsync(IdentityUser u, string? name, CancellationToken ct) { u.UserName = name; return Task.CompletedTask; }
        public Task<string?> GetNormalizedUserNameAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.NormalizedUserName);
        public Task SetNormalizedUserNameAsync(IdentityUser u, string? name, CancellationToken ct) { u.NormalizedUserName = name; return Task.CompletedTask; }
        public Task SetPasswordHashAsync(IdentityUser u, string? hash, CancellationToken ct) { u.PasswordHash = hash; return Task.CompletedTask; }
        public Task<string?> GetPasswordHashAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.PasswordHash);
        public Task<bool> HasPasswordAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.PasswordHash is not null);
        public Task SetEmailAsync(IdentityUser u, string? email, CancellationToken ct) { u.Email = email; return Task.CompletedTask; }
        public Task<string?> GetEmailAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.Email);
        public Task<bool> GetEmailConfirmedAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.EmailConfirmed);
        public Task SetEmailConfirmedAsync(IdentityUser u, bool confirmed, CancellationToken ct) { u.EmailConfirmed = confirmed; return Task.CompletedTask; }
        public Task<IdentityUser?> FindByEmailAsync(string email, CancellationToken ct) => Task.FromResult(users.Find(u => u.NormalizedEmail == email));
        public Task<string?> GetNormalizedEmailAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.NormalizedEmail);
        public Task SetNormalizedEmailAsync(IdentityUser u, string? email, CancellationToken ct) { u.NormalizedEmail = email; return Task.CompletedTask; }
        public Task<DateTimeOffset?> GetLockoutEndDateAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.LockoutEnd);
        public Task SetLockoutEndDateAsync(IdentityUser u, DateTimeOffset? end, CancellationToken ct) { u.LockoutEnd = end; return Task.CompletedTask; }
        public Task<int> IncrementAccessFailedCountAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(++u.AccessFailedCount);
        public Task ResetAccessFailedCountAsync(IdentityUser u, CancellationToken ct) { u.AccessFailedCount = 0; return Task.CompletedTask; }
        public Task<int> GetAccessFailedCountAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.AccessFailedCount);
        public Task<bool> GetLockoutEnabledAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.LockoutEnabled);
        public Task SetLockoutEnabledAsync(IdentityUser u, bool enabled, CancellationToken ct) { u.LockoutEnabled = enabled; return Task.CompletedTask; }
        public Task SetSecurityStampAsync(IdentityUser u, string stamp, CancellationToken ct) { u.SecurityStamp = stamp; return Task.CompletedTask; }
        public Task<string?> GetSecurityStampAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.SecurityStamp);
        public Task SetPhoneNumberAsync(IdentityUser u, string? number, CancellationToken ct) { u.PhoneNumber = number; return Task.CompletedTask; }
        public Task<string?> GetPhoneNumberAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.PhoneNumber);
        public Task<bool> GetPhoneNumberConfirmedAsync(IdentityUser u, CancellationToken ct) => Task.FromResult(u.PhoneNumberConfirmed);
        public Task SetPhoneNumberConfirmedAsync(IdentityUser u, bool confirmed, CancellationToken ct) { u.PhoneNumberConfirmed = confirmed; return Task.CompletedTask; }
    }
}
