using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Identity;
using Ramsha.Identity.Api;
using Ramsha.Identity.Application;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using UserContract = Ramsha.Identity.Contracts.IRamshaIdentityUserService<Ramsha.Identity.Contracts.RamshaIdentityUserDto, Ramsha.Identity.Contracts.CreateRamshaIdentityUserDto, Ramsha.Identity.Contracts.UpdateRamshaIdentityUserDto, System.Guid>;
using RoleContract = Ramsha.Identity.Contracts.IRamshaIdentityRoleService<Ramsha.Identity.Contracts.RamshaIdentityRoleDto, Ramsha.Identity.Contracts.CreateRamshaIdentityRoleDto, Ramsha.Identity.Contracts.UpdateRamshaIdentityRoleDto, System.Guid>;
using UserBackend = Ramsha.Identity.Application.RamshaIdentityUserService<Ramsha.Identity.Domain.RamshaIdentityUser, Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid, Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserLogin<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserToken<System.Guid>, Ramsha.Identity.Contracts.RamshaIdentityUserDto, Ramsha.Identity.Contracts.CreateRamshaIdentityUserDto, Ramsha.Identity.Contracts.UpdateRamshaIdentityUserDto>;
using RoleBackend = Ramsha.Identity.Application.RamshaIdentityRoleService<Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid, Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>, Ramsha.Identity.Contracts.RamshaIdentityRoleDto, Ramsha.Identity.Contracts.CreateRamshaIdentityRoleDto, Ramsha.Identity.Contracts.UpdateRamshaIdentityRoleDto>;

namespace Ramsha.Tests;

public class IdentityServiceReplacementTests
{
    [Fact]
    public async Task Builder_replacements_reach_real_generic_controllers_and_default_aliases()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthorization(o => o.AddPolicy(IdentityApiPolicies.Management,
            p => p.RequireAssertion(_ => true))); // Dispatch test only; auth is covered separately.
        builder.Services.AddRamsha(r => r.AddIdentity(identity => identity
            .ReplaceUserService<ConsumerUsers>().ReplaceRoleService<ConsumerRoles>()));
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var id = Guid.NewGuid();
        using var response = await client.GetAsync($"/api/users/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("consumer-user", (await response.Content.ReadFromJsonAsync<RamshaIdentityUserDto>())!.UserName);
        using var roleResponse = await client.GetAsync($"/api/roles/{id}");
        Assert.Equal(HttpStatusCode.OK, roleResponse.StatusCode);
        Assert.Equal("consumer-role", (await roleResponse.Content.ReadFromJsonAsync<RamshaIdentityRoleDto>())!.Name);
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.IsType<ConsumerUsers>(services.GetRequiredService<UserContract>());
        Assert.IsType<ConsumerRoles>(services.GetRequiredService<RoleContract>());
        Assert.Equal("consumer-user", (await services.GetRequiredService<IRamshaIdentityUserService>().Get(id)).Value!.UserName);
        Assert.Equal("consumer-role", (await services.GetRequiredService<IRamshaIdentityRoleService>().Get(id)).Value!.Name);
        var actions = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>();
        Assert.Contains(actions, a => a.ControllerTypeInfo.AsType() == typeof(RamshaIdentityUserController<RamshaIdentityUserDto, CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto, Guid>));
        // Run only Identity's validator, not EF's unrelated migration init hook.
        await ValidateIdentity(services);
    }

    [Fact]
    public async Task Base_calls_use_original_generic_backend_not_the_replacement_again()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new CallCounter());
        // Existing concrete registrations must retain the original TryAdd
        // behavior; don't override them while wiring the facade's backend.
        services.AddSingleton<UserBackend>(new LegacyUsers());
        services.AddSingleton<RoleBackend>(new LegacyRoles());
        services.PrepareOptions<RamshaIdentityServiceOptions>(o => o
            .ReplaceUserService<DelegatingUsers>().ReplaceRoleService<DelegatingRoles>());
        services.AddRamshaIdentityApplicationServices();
        using var root = services.BuildServiceProvider();
        using var scope = root.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserContract>().Get(Guid.NewGuid());
        var role = await scope.ServiceProvider.GetRequiredService<RoleContract>().Get(Guid.NewGuid());
        Assert.Equal("legacy-user", user.Value!.UserName);
        Assert.Equal("legacy-role", role.Value!.Name);
        Assert.Equal(1, root.GetRequiredService<CallCounter>().Users);
        Assert.Equal(1, root.GetRequiredService<CallCounter>().Roles);
        await ValidateIdentity(scope.ServiceProvider);
    }

    [Fact]
    public async Task Default_aliases_preserve_legacy_generic_replacements()
    {
        var services = new ServiceCollection();
        services.PrepareOptions<RamshaTypeReplacementOptions>(o => o
            .ReplaceIdentityUserService<LegacyUsers>()
            .ReplaceIdentityRoleService<LegacyRoles>());
        services.AddRamshaIdentityApplicationServices();
        using var root = services.BuildServiceProvider();
        using var scope = root.CreateScope();
        Assert.IsType<LegacyUsers>(scope.ServiceProvider.GetRequiredService<UserContract>());
        Assert.IsType<LegacyRoles>(scope.ServiceProvider.GetRequiredService<RoleContract>());
        Assert.Equal("legacy-user", (await scope.ServiceProvider.GetRequiredService<IRamshaIdentityUserService>().Get(Guid.NewGuid())).Value!.UserName);
        Assert.Equal("legacy-role", (await scope.ServiceProvider.GetRequiredService<IRamshaIdentityRoleService>().Get(Guid.NewGuid())).Value!.Name);
        await ValidateIdentity(scope.ServiceProvider);
    }

    [Fact]
    public async Task Default_facade_handles_custom_entities_without_user_role_relationship_generics()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddIdentity(o => o.ReplaceUserService<ConsumerUsers>().ReplaceRoleService<ConsumerRoles>())
            .PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceIdentityEntities<CustomUser, CustomRole>()));
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        Assert.IsType<ConsumerUsers>(scope.ServiceProvider.GetRequiredService<UserContract>());
        await ValidateIdentity(scope.ServiceProvider); // Constructs the real configured generic managers/stores; no CRUD/SQL.
        var types = builder.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        var backend = types.GetIdentityUserServiceOrBase().ImplementationType;
        Assert.Equal(typeof(CustomUser), backend.GenericTypeArguments[0]);
        Assert.Equal(typeof(CustomRole), backend.GenericTypeArguments[1]);
    }

    [Fact]
    public async Task Custom_DTOs_and_key_bind_to_matching_generic_controllers_without_default_aliases()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthorization(o => o.AddPolicy(IdentityApiPolicies.Management,
            p => p.RequireAssertion(_ => true))); // Dispatch test only; auth is covered separately.
        builder.Services.AddRamsha(r => r.AddIdentity(o => o.ReplaceUserService<StringUsers>().ReplaceRoleService<StringRoles>())
            .PrepareOptions<RamshaTypeReplacementOptions>(o =>
            {
                o.ReplaceIdentityEntities<StringUser, StringRole, string>();
                o.ReplaceBase<RamshaIdentityUserDto, CustomUserDto>();
                o.ReplaceBase<CreateRamshaIdentityUserDto, CustomCreateUser>();
                o.ReplaceBase<UpdateRamshaIdentityUserDto, CustomUpdateUser>();
                o.ReplaceBase<RamshaIdentityRoleDto, CustomRoleDto>();
            }));
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var user = await client.GetFromJsonAsync<CustomUserDto>("/api/users/user-42");
        Assert.Equal("user-42", user!.Id); Assert.Equal("custom", user.Department);
        var role = await client.GetFromJsonAsync<CustomRoleDto>("/api/roles/role-42");
        Assert.Equal("role-42", role!.Id); Assert.Equal("custom", role.Category);
        using var scope = app.Services.CreateScope();
        Assert.Null(scope.ServiceProvider.GetService<IRamshaIdentityUserService>());
        Assert.Null(scope.ServiceProvider.GetService<IRamshaIdentityRoleService>());
        await ValidateIdentity(scope.ServiceProvider);
    }

    [Fact]
    public void DTO_and_key_mismatches_fail_during_registration_with_configured_contract()
    {
        var services = new ServiceCollection();
        services.PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceIdentityEntities<StringUser, StringRole, string>());
        services.PrepareOptions<RamshaIdentityServiceOptions>(o => o.ReplaceUserService<ConsumerUsers>());
        var error = Assert.Throws<RamshaException>(() => services.AddRamshaIdentityApplicationServices());
        Assert.Contains(nameof(ConsumerUsers), error.Message);
        Assert.Contains("System.String", error.Message);
        Assert.Contains("configured contract", error.Message);
    }

    [Fact]
    public void Interface_or_abstract_replacement_fails_early()
    {
        Assert.Throws<RamshaException>(() => Services(o => o.ReplaceUserService<IRamshaIdentityUserService>()));
        Assert.Throws<RamshaException>(() => Services(o => o.ReplaceRoleService<AbstractRoles>()));
    }

    [Fact]
    public void Mixed_old_and_new_replacement_for_same_service_fails_clearly()
    {
        var services = new ServiceCollection();
        services.PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceIdentityUserService<LegacyUsers>());
        services.PrepareOptions<RamshaIdentityServiceOptions>(o => o.ReplaceUserService<ConsumerUsers>());
        var error = Assert.Throws<RamshaException>(() => services.AddRamshaIdentityApplicationServices());
        Assert.Contains("both a legacy", error.Message);
    }

    [Fact]
    public async Task Missing_constructor_dependency_is_reported_at_initialization_not_first_request()
    {
        var services = Services(o => o.ReplaceUserService<NeedsDependency>());
        using var root = services.BuildServiceProvider();
        using var scope = root.CreateScope();
        var error = await Assert.ThrowsAsync<RamshaException>(() => ValidateIdentity(scope.ServiceProvider));
        Assert.Contains(nameof(NeedsDependency), error.Message);
        Assert.Contains("constructor dependencies", error.Message);
        Assert.NotNull(error.InnerException);
    }

    [Fact]
    public async Task Generic_facade_forwards_every_user_operation_without_reimplementing_logic()
    {
        var backend = new Mock<UserContract>();
        backend.SetReturnsDefault(Task.FromResult<IRamshaResult>(RamshaResults.Success()));
        backend.SetReturnsDefault(Task.FromResult<RamshaResult<RamshaIdentityUserDto>>(new RamshaIdentityUserDto()));
        backend.SetReturnsDefault(Task.FromResult<RamshaResult<List<RamshaIdentityUserDto>>>(new List<RamshaIdentityUserDto>()));
        backend.SetReturnsDefault(Task.FromResult<RamshaResult<List<string>>>(new List<string>()));
        backend.SetReturnsDefault(Task.FromResult<RamshaResult<string>>("created"));
        var services = Services(o => o.ReplaceUserService<RamshaIdentityUserService>());
        var key = services.Last(d => d.ServiceType == typeof(UserContract) && d.IsKeyedService).ServiceKey;
        services.AddKeyedSingleton<UserContract>(key, backend.Object);
        using var root = services.BuildServiceProvider();
        var facade = root.GetRequiredService<UserContract>();
        var id = Guid.NewGuid(); var create = new CreateRamshaIdentityUserDto(); var update = new UpdateRamshaIdentityUserDto();
        await facade.Get(id); await facade.GetList(); await facade.Create(create); await facade.Update(id, update); await facade.Delete(id);
        await facade.AddToRoleAsync(id, "Reader"); await facade.RemoveFromRoleAsync(id, "Reader");
        await facade.SetRolesAsync(id, ["Reader"]); await facade.GetRolesAsync(id);
        await facade.ChangePasswordAsync(id, "old", "new"); await facade.SetPasswordAsync(id, "new");
        await facade.SetEmailAsync(id, "a@example.test"); await facade.SetUserNameAsync(id, "renamed");
        await facade.SetLockoutAsync(id, null); await facade.UnlockAsync(id);
        Assert.Equal(15, backend.Invocations.Count);
        Assert.All(backend.Invocations.GroupBy(i => i.Method.Name), group => Assert.Single(group));
    }

    [Fact]
    public async Task Generic_facade_forwards_every_role_operation()
    {
        var backend = new Mock<RoleContract>();
        backend.SetReturnsDefault(Task.FromResult<IRamshaResult>(RamshaResults.Success()));
        backend.SetReturnsDefault(Task.FromResult<RamshaResult<RamshaIdentityRoleDto>>(new RamshaIdentityRoleDto()));
        backend.SetReturnsDefault(Task.FromResult<RamshaResult<List<RamshaIdentityRoleDto>>>(new List<RamshaIdentityRoleDto>()));
        backend.SetReturnsDefault(Task.FromResult<RamshaResult<string>>("created"));
        var services = Services(o => o.ReplaceRoleService<RamshaIdentityRoleService>());
        var key = services.Last(d => d.ServiceType == typeof(RoleContract) && d.IsKeyedService).ServiceKey;
        services.AddKeyedSingleton<RoleContract>(key, backend.Object);
        using var root = services.BuildServiceProvider();
        var facade = root.GetRequiredService<RoleContract>();
        var id = Guid.NewGuid();
        await facade.Get(id); await facade.GetList(); await facade.Create(new());
        await facade.Update(id, new()); await facade.Delete(id);
        Assert.Equal(5, backend.Invocations.Count);
        Assert.All(backend.Invocations.GroupBy(i => i.Method.Name), group => Assert.Single(group));
    }

    [Fact]
    public async Task Alias_facade_and_generic_backend_use_the_same_request_scope()
    {
        var services = new ServiceCollection();
        services.AddScoped<CallCounter>();
        services.AddTransient<UserBackend, ScopedBackendUsers>();
        services.PrepareOptions<RamshaIdentityServiceOptions>(o => o.ReplaceUserService<DelegatingUsers>());
        services.AddRamshaIdentityApplicationServices();
        using var root = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var scopeIds = new List<Guid>();
        for (var i = 0; i < 2; i++)
        {
            using var scope = root.CreateScope();
            var counter = scope.ServiceProvider.GetRequiredService<CallCounter>();
            var value = await scope.ServiceProvider.GetRequiredService<IRamshaIdentityUserService>().Get(Guid.NewGuid());
            Assert.Equal(counter.Id.ToString(), value.Value!.Id);
            Assert.Equal(1, counter.Users);
            Assert.Equal(1, counter.BackendUsers);
            scopeIds.Add(counter.Id);
        }
        Assert.NotEqual(scopeIds[0], scopeIds[1]);
    }

    [Fact]
    public void Role_contract_mismatch_also_reports_configured_key_type()
    {
        var services = new ServiceCollection();
        services.PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceIdentityEntities<StringUser, StringRole, string>());
        services.PrepareOptions<RamshaIdentityServiceOptions>(o => o.ReplaceRoleService<ConsumerRoles>());
        var error = Assert.Throws<RamshaException>(() => services.AddRamshaIdentityApplicationServices());
        Assert.Contains(nameof(ConsumerRoles), error.Message);
        Assert.Contains("System.String", error.Message);
    }

    [Fact]
    public async Task Loading_Identity_assembly_does_not_require_Identity_services_in_unrelated_hosts()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Services.AddRamsha(r => r.AddModule<UnrelatedModule>());
        await using var app = builder.Build(); // ValidateOnBuild also checks discovered hook constructors.
        Assert.DoesNotContain(app.Services.GetRequiredService<IOptions<RamshaHooksOptions>>().Value.InitHookContributors,
            t => t.Name == "IdentityServiceValidationContributor");
    }

    public sealed class UnrelatedModule : RamshaModule { }

    private static ServiceCollection Services(Action<RamshaIdentityServiceOptions> configure)
    {
        var services = new ServiceCollection();
        services.PrepareOptions(configure);
        services.AddRamshaIdentityApplicationServices();
        return services;
    }

    private static async Task ValidateIdentity(IServiceProvider services)
    {
        var type = Assert.Single(services.GetRequiredService<IOptions<RamshaHooksOptions>>().Value.InitHookContributors
            .Where(t => t.Name == "IdentityServiceValidationContributor"));
        await ((IInitHookContributor)services.GetRequiredService(type)).OnInitialize(new(services));
    }

    public class ConsumerUsers : RamshaIdentityUserService
    {
        public override Task<RamshaResult<RamshaIdentityUserDto>> Get(Guid id)
            => Task.FromResult<RamshaResult<RamshaIdentityUserDto>>(new RamshaIdentityUserDto { Id = id.ToString(), UserName = "consumer-user" });
    }
    public class ConsumerRoles : RamshaIdentityRoleService
    {
        public override Task<RamshaResult<RamshaIdentityRoleDto>> Get(Guid id)
            => Task.FromResult<RamshaResult<RamshaIdentityRoleDto>>(new RamshaIdentityRoleDto { Id = id.ToString(), Name = "consumer-role" });
    }
    public class CallCounter
    {
        public Guid Id { get; } = Guid.NewGuid();
        public int Users;
        public int Roles;
        public int BackendUsers;
    }
    public class ScopedBackendUsers(CallCounter counter) : UserBackend(null!, null!)
    {
        public override Task<RamshaResult<RamshaIdentityUserDto>> Get(Guid id)
        {
            counter.BackendUsers++;
            return Task.FromResult<RamshaResult<RamshaIdentityUserDto>>(new RamshaIdentityUserDto { Id = counter.Id.ToString() });
        }
    }
    public class DelegatingUsers(CallCounter counter) : RamshaIdentityUserService
    {
        public override Task<RamshaResult<RamshaIdentityUserDto>> Get(Guid id) { counter.Users++; return base.Get(id); }
    }
    public class DelegatingRoles(CallCounter counter) : RamshaIdentityRoleService
    {
        public override Task<RamshaResult<RamshaIdentityRoleDto>> Get(Guid id) { counter.Roles++; return base.Get(id); }
    }
    public class LegacyUsers() : UserBackend(null!, null!)
    {
        public override Task<RamshaResult<RamshaIdentityUserDto>> Get(Guid id)
            => Task.FromResult<RamshaResult<RamshaIdentityUserDto>>(new RamshaIdentityUserDto { UserName = "legacy-user" });
    }
    public class LegacyRoles() : RoleBackend(null!, null!)
    {
        public override Task<RamshaResult<RamshaIdentityRoleDto>> Get(Guid id)
            => Task.FromResult<RamshaResult<RamshaIdentityRoleDto>>(new RamshaIdentityRoleDto { Name = "legacy-role" });
    }
    public class CustomUser : RamshaIdentityUser { }
    public class CustomRole : RamshaIdentityRole { }
    public class StringUser : RamshaIdentityUser<string> { }
    public class StringRole : RamshaIdentityRole<string> { }
    public class CustomUserDto : RamshaIdentityUserDto { public string Department { get; set; } = "custom"; }
    public class CustomCreateUser : CreateRamshaIdentityUserDto { }
    public class CustomUpdateUser : UpdateRamshaIdentityUserDto { }
    public class CustomRoleDto : RamshaIdentityRoleDto { public string Category { get; set; } = "custom"; }
    public class StringUsers : RamshaIdentityUserServiceBase<CustomUserDto, CustomCreateUser, CustomUpdateUser, string>
    {
        public override Task<RamshaResult<CustomUserDto>> Get(string id)
            => Task.FromResult<RamshaResult<CustomUserDto>>(new CustomUserDto { Id = id });
    }
    public class StringRoles : RamshaIdentityRoleServiceBase<CustomRoleDto, CreateRamshaIdentityRoleDto, UpdateRamshaIdentityRoleDto, string>
    {
        public override Task<RamshaResult<CustomRoleDto>> Get(string id)
            => Task.FromResult<RamshaResult<CustomRoleDto>>(new CustomRoleDto { Id = id });
    }
    public abstract class AbstractRoles : RamshaIdentityRoleService { }
    public interface IMissingDependency { }
    public class NeedsDependency(IMissingDependency dependency) : RamshaIdentityUserService { }
}
