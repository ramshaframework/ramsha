using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;

namespace Ramsha.Tests;

public class CommonDomainTests
{
    private sealed class SoftDeleteFilter;
    private sealed class TenantFilter;

    private sealed class GuidEntity : Entity<Guid>;
    private sealed class NonGenericEntity : IEntity
    {
        public object GetId() => 1;
    }
    private sealed class NotAnEntity;

    [Fact]
    public async Task GlobalQueryFilterManager_supports_defaults_nesting_and_async_isolation()
    {
        var services = new ServiceCollection();
        services.AddOptions<GlobalQueryFilterOptions>()
            .Configure(o => o.DefaultStates[typeof(TenantFilter)] = new GlobalQueryFilterState(false));
        services.AddSingleton<IGlobalQueryFilterManager, GlobalQueryFilterManager>();
        services.AddSingleton(typeof(IGlobalQueryFilterManager<>), typeof(GlobalQueryFilterManager<>));
        await using var provider = services.BuildServiceProvider();
        var filters = provider.GetRequiredService<IGlobalQueryFilterManager>();

        Assert.True(filters.IsEnabled<SoftDeleteFilter>());
        Assert.False(filters.IsEnabled<TenantFilter>());

        using (filters.Disable<SoftDeleteFilter>())
        {
            Assert.False(filters.IsEnabled<SoftDeleteFilter>());
            using (filters.Disable<SoftDeleteFilter>())
                Assert.False(filters.IsEnabled<SoftDeleteFilter>());
            // Still disabled because inner Disable was a no-op.
            Assert.False(filters.IsEnabled<SoftDeleteFilter>());
        }
        Assert.True(filters.IsEnabled<SoftDeleteFilter>());

        var filterDisabled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblingChecked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var disabledTask = Task.Run(async () =>
        {
            using (filters.Disable<SoftDeleteFilter>())
            {
                filterDisabled.SetResult();
                await siblingChecked.Task;
                Assert.False(filters.IsEnabled<SoftDeleteFilter>());
            }
        });
        var siblingTask = Task.Run(async () =>
        {
            await filterDisabled.Task;
            Assert.True(filters.IsEnabled<SoftDeleteFilter>());
            siblingChecked.SetResult();
        });

        await Task.WhenAll(disabledTask, siblingTask);
    }

    [Fact]
    public async Task ConnectionStringResolver_resolves_default_aliases_case_insensitively()
    {
        var options = new ConnectionStringsOptions();
        options.SetConnectionString("Default", "Data Source=default.db");
        options.SetConnectionString("Identity", "Data Source=identity.db");
        options.ConfigureAliases(a =>
        {
            a.Map("Identity", "Auth");
            a.Map("Identity", ["Users", "Roles"]);
        });

        Assert.Throws<KeyNotFoundException>(() => options.ConfigureAliases(a => a.Map("Missing", "Alias")));

        var resolver = new DefaultConnectionStringResolver(Options.Create(options));
        Assert.Equal("Data Source=default.db", resolver.Resolve());
        Assert.Equal("Data Source=default.db", resolver.Resolve("Unknown"));
        Assert.Equal("Data Source=identity.db", resolver.Resolve("auth"));
        Assert.Equal("Data Source=identity.db", await resolver.ResolveAsync("USERS"));
        Assert.Equal("Data Source=identity.db", resolver.Resolve("roles"));
    }

    [Fact]
    public void EntityHelper_converts_ids_and_finds_primary_key_types()
    {
        var id = Guid.NewGuid();
        Assert.Equal(id, EntityHelper.ConvertId<Guid>(id.ToString()));
        Assert.Equal(42, EntityHelper.ConvertId<int>("42"));
        Assert.Equal(999L, EntityHelper.ConvertId<long>("999"));
        Assert.Equal("abc", EntityHelper.ConvertId<string>("abc"));

        Assert.Equal(typeof(Guid), EntityHelper.FindPrimaryKeyType(typeof(GuidEntity)));
        Assert.Null(EntityHelper.FindPrimaryKeyType(typeof(NonGenericEntity)));
        Assert.Throws<Exception>(() => EntityHelper.FindPrimaryKeyType(typeof(NotAnEntity)));
    }

    [Fact]
    public void CurrentOrganization_validates_nested_scope_and_restores_on_dispose()
    {
        var current = new CurrentOrganization();
        var company1 = Guid.NewGuid();
        var branch1 = Guid.NewGuid();
        var company2 = Guid.NewGuid();

        Assert.Null(current.CompanyId);
        Assert.Null(current.BranchId);
        Assert.Throws<RamshaErrorException>(() => current.RequireCompanyId());
        Assert.Throws<RamshaErrorException>(() => current.RequireBranchId());
        Assert.Throws<RamshaErrorException>(() => current.Change(Guid.Empty));
        Assert.Throws<RamshaErrorException>(() => current.Change(null, branch1));

        using (var outer = current.Change(company1, branch1))
        {
            Assert.Equal(company1, current.RequireCompanyId());
            Assert.Equal(branch1, current.RequireBranchId());

            using (current.Change(company2))
            {
                Assert.Equal(company2, current.CompanyId);
                Assert.Null(current.BranchId);
            }

            Assert.Equal(company1, current.CompanyId);
            Assert.Equal(branch1, current.BranchId);
            outer.Dispose();
            outer.Dispose(); // Idempotent dispose.
        }

        Assert.Null(current.CompanyId);
        Assert.Null(current.BranchId);
    }
}
