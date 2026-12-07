using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Domain;

namespace Ramsha.Tests;

public class PermissionDefinitionTests
{
    [Fact]
    public async Task Unrestricted_definitions_return_all_registered_providers_including_children()
    {
        using var services = CreateServices();
        var definitions = await services.GetRequiredService<PermissionsService>().GetDefinitionsAsync();

        foreach (var name in new[] { "products", "products:create", "products:create:batch" })
        {
            var definition = Assert.Single(definitions, d => d.Name == name);
            Assert.Equal("catalog", definition.GroupName);
            Assert.Equal(new[] { "U", "R" }, definition.Providers);
        }
    }

    [Fact]
    public async Task Explicit_provider_restrictions_are_preserved()
    {
        using var services = CreateServices();
        var definitions = await services.GetRequiredService<PermissionsService>().GetDefinitionsAsync();
        var restricted = Assert.Single(definitions, d => d.Name == "products:restricted");

        Assert.Equal(new[] { "R" }, restricted.Providers);
        Assert.Equal("Restricted action", restricted.Description);
    }

    [Fact]
    public async Task Response_expansion_does_not_mutate_cached_definitions()
    {
        using var services = CreateServices();
        var service = services.GetRequiredService<PermissionsService>();
        var manager = services.GetRequiredService<IPermissionDefinitionManager>();
        var response = await service.GetDefinitionsAsync();
        Assert.Empty((await manager.GetPermissionAsync("products"))!.Providers);
        Assert.Empty((await manager.GetPermissionAsync("products:create"))!.Providers);

        // A caller changing a DTO must not change authorization definitions,
        // another DTO's list, or subsequent responses.
        Assert.Single(response, d => d.Name == "products").Providers.Clear();
        Assert.Equal(new[] { "U", "R" }, Assert.Single(response, d => d.Name == "products:create").Providers);
        Assert.Single(response, d => d.Name == "products:restricted").Providers.Add("U");
        Assert.Equal(new[] { "R" }, (await manager.GetPermissionAsync("products:restricted"))!.Providers);
        var next = await service.GetDefinitionsAsync();
        Assert.Equal(new[] { "U", "R" }, Assert.Single(next, d => d.Name == "products").Providers);
    }

    [Fact]
    public async Task No_registered_providers_returns_empty_list()
    {
        using var services = CreateServices(registerResolvers: false);
        var definitions = await services.GetRequiredService<PermissionsService>().GetDefinitionsAsync();
        Assert.Empty(Assert.Single(definitions, d => d.Name == "products").Providers);
    }

    [Fact]
    public async Task Group_tree_and_flattened_definitions_have_the_same_group_name()
    {
        using var services = CreateServices();
        var manager = services.GetRequiredService<IPermissionDefinitionManager>();
        var group = (await manager.GetGroupAsync("catalog"))!;
        var parent = Assert.Single(group.Permissions, p => p.Name == "products");
        var child = Assert.Single(parent.Children);
        var grandchild = Assert.Single(child.Children);
        Assert.Equal(group.Name, parent.GroupName);
        Assert.Equal(group.Name, child.GroupName);
        Assert.Equal(group.Name, grandchild.GroupName);
        Assert.Same(grandchild, await manager.GetPermissionAsync(grandchild.Name));
    }

    private static ServiceProvider CreateServices(bool registerResolvers = true)
    {
        var options = new RamshaPermissionOptions();
        options.DefinitionProviders.Add<Definitions>();
        if (registerResolvers)
        {
            options.ValueResolvers.Add<UserResolver>();
            options.ValueResolvers.Add<RoleResolver>();
        }

        return new ServiceCollection().AllowPermissionManagementForTests()
            .AddSingleton<IOptions<RamshaPermissionOptions>>(Options.Create(options))
            .AddSingleton<Definitions>()
            .AddSingleton<UserResolver>()
            .AddSingleton<RoleResolver>()
            .AddSingleton<IPermissionDefinitionStore, InMemoryPermissionDefinitionStore>()
            .AddSingleton<IPermissionDefinitionManager, PermissionDefinitionManager>()
            .AddSingleton<PermissionProviderResolversManager>()
            .AddSingleton(Mock.Of<IPermissionManager>())
            .AddTransient<PermissionsService>()
            .BuildServiceProvider();
    }

    public class Definitions : IPermissionDefinitionProvider
    {
        public void Define(IPermissionDefinitionContext context)
        {
            context.Group("catalog", group =>
            {
                group.Permission("products").Children(children =>
                {
                    var child = children.Add("products:create");
                    new PermissionBuilder(child).Children(grandchildren => grandchildren.Add("products:create:batch"));
                });
                group.Permission("products:restricted", "Restricted action").WithProviders(["R"]);
            });
        }
    }

    public class UserResolver() : PermissionValueResolver("U")
    {
        public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
            => Task.FromResult(PermissionStatus.None);
    }

    public class RoleResolver() : PermissionValueResolver("R")
    {
        public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
            => Task.FromResult(PermissionStatus.None);
    }
}
