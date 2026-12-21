using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Tests;

public class CoreModularityAndTypeReplacementTests
{
    private class BaseService;
    private sealed class DerivedService : BaseService;
    private sealed class UnrelatedService;
    private sealed class TypedKey : IRamshaTypedKey;

    private sealed class TrackedOptions
    {
        public List<string> Steps { get; } = [];
    }

    private sealed class DependencyModule : RamshaModule
    {
        public override void Prepare(PrepareContext context)
            => context.PrepareOptions<TrackedOptions>(o => o.Steps.Add("dep:prepare"));

        public override void BuildServices(BuildServicesContext context)
            => context.Services.Configure<TrackedOptions>(o => o.Steps.Add("dep:build"));
    }

    private sealed class RootModule : RamshaModule
    {
        public override void Register(RegisterContext context)
            => context.DependsOn<DependencyModule>();

        public override void Prepare(PrepareContext context)
            => context.PrepareOptions<TrackedOptions>(o => o.Steps.Add("root:prepare"));

        public override void BuildServices(BuildServicesContext context)
            => context.Services.Configure<TrackedOptions>(o => o.Steps.Add("root:build"));
    }

    [Fact]
    public void TypeReplacementOptions_replaces_base_and_typed_keys_and_validates_inputs()
    {
        var options = new RamshaTypeReplacementOptions();

        Assert.Equal(typeof(BaseService), options.GetOrSelf<BaseService>());
        Assert.Null(options.GetOrNull<BaseService>());
        Assert.False(options.TryGet(typeof(BaseService), out _));

        options.ReplaceBase<BaseService, DerivedService>();
        Assert.Equal(typeof(DerivedService), options.GetOrSelf<BaseService>());
        Assert.Equal(typeof(DerivedService), options.GetOrNull<BaseService>());
        Assert.True(options.TryGet(typeof(BaseService), out var resolved));
        Assert.Equal(typeof(DerivedService), resolved);

        options.Replace<TypedKey, UnrelatedService>();
        Assert.Equal(typeof(UnrelatedService), options.GetOrNull<TypedKey>());

        Assert.Throws<ArgumentException>(() => options.ReplaceBase(typeof(BaseService), typeof(UnrelatedService)));
        Assert.Throws<ArgumentException>(() => options.Replace(typeof(UnrelatedService), typeof(DerivedService)));
    }

    [Fact]
    public void TypeList_enforces_base_type_and_deduplicates_with_TryAdd()
    {
        var list = new TypeList<BaseService>();

        Assert.True(list.TryAdd<DerivedService>());
        Assert.False(list.TryAdd<DerivedService>());
        Assert.Single(list);
        Assert.Equal(0, list.IndexOf(typeof(DerivedService)));
        Assert.True(list.Contains<DerivedService>());

        Assert.Throws<ArgumentException>(() => list.Add(typeof(UnrelatedService)));
        Assert.Throws<ArgumentException>(() => list.Insert(0, typeof(UnrelatedService)));
        Assert.Throws<ArgumentException>(() => list[0] = typeof(UnrelatedService));
    }

    [Fact]
    public void RamshaBuilder_deduplicates_modules_and_runs_dependencies_before_root()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var engine = services.AddRamsha(builder =>
        {
            builder.AddModule<RootModule>();
            builder.AddModule<RootModule>();
            builder.PrepareOptions<TrackedOptions>(o => o.Steps.Add("builder:prepare"));
        });

        var moduleTypes = engine.Modules.Select(m => m.Type).ToList();
        Assert.Equal(2, moduleTypes.Count);
        Assert.True(moduleTypes.IndexOf(typeof(DependencyModule)) < moduleTypes.IndexOf(typeof(RootModule)));

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrackedOptions>>().Value;
        Assert.Equal(["dep:build", "root:build"], options.Steps);
    }

    [Fact]
    public async Task Engine_rejects_configuring_the_same_instance_twice()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var engine = services.AddRamsha(builder => builder.AddModule<DependencyModule>());

        await Assert.ThrowsAsync<RamshaException>(() => engine.ConfigureAsync());
    }
}
