using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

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

    private class CountingModule : RamshaModule
    {
        public int Registrations { get; private set; }
        public int Preparations { get; private set; }
        public int Builds { get; private set; }

        public override void Register(RegisterContext context) => Registrations++;
        public override void Prepare(PrepareContext context) => Preparations++;
        public override void BuildServices(BuildServicesContext context) => Builds++;
    }

    private sealed class CountingDependency : CountingModule;

    private sealed class CountingRoot : CountingModule
    {
        public override void Register(RegisterContext context)
        {
            base.Register(context);
            context.DependsOn<CountingDependency>();
        }
    }

    private sealed class CountingOther : CountingModule
    {
        public override void Register(RegisterContext context)
        {
            base.Register(context);
            context.DependsOn<CountingDependency>();
        }
    }

    private sealed class FlakyRegistrationModule : CountingModule
    {
        public bool Fail { get; set; } = true;
        public override void Register(RegisterContext context)
        {
            base.Register(context);
            if (Fail) throw new InvalidOperationException("registration failed");
        }
    }

    private sealed class FlakyBuildModule : CountingModule
    {
        public bool Fail { get; set; } = true;
        public override void BuildServices(BuildServicesContext context)
        {
            base.BuildServices(context);
            if (Fail) throw new InvalidOperationException("build failed");
        }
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

    [Fact]
    public async Task Repeated_host_registrations_reuse_the_engine_and_configure_each_module_once()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var first = services.AddRamsha(builder => builder
            .AddModule<CountingRoot>()
            .AddModule<CountingRoot>()
            .PrepareOptions<TrackedOptions>(options => options.Steps.Add("first")));
        var root = Assert.IsType<CountingRoot>(first.Modules.Single(module => module.Type == typeof(CountingRoot)).Instance);
        var dependency = Assert.IsType<CountingDependency>(first.Modules.Single(module => module.Type == typeof(CountingDependency)).Instance);

        var second = await services.AddRamshaAsync(builder => builder
            .AddModule<CountingRoot>()
            .AddModule<CountingDependency>()
            .AddModule<CountingOther>()
            .PrepareOptions<TrackedOptions>(options => options.Steps.Add("second")));
        var third = services.AddRamsha(builder => builder.AddModule<CountingOther>());

        Assert.Same(first, second);
        Assert.Same(first, third);
        Assert.Same(root, third.Modules.Single(module => module.Type == typeof(CountingRoot)).Instance);
        Assert.Same(dependency, third.Modules.Single(module => module.Type == typeof(CountingDependency)).Instance);
        Assert.Equal(3, third.Modules.Count);
        foreach (var module in third.Modules)
        {
            var counting = Assert.IsAssignableFrom<CountingModule>(module.Instance);
            Assert.Equal(1, counting.Registrations);
            Assert.Equal(1, counting.Preparations);
            Assert.Equal(1, counting.Builds);
            Assert.Single(services.Where(descriptor => descriptor.ServiceType == module.Type));
        }

        Assert.Single(services.Where(descriptor => descriptor.ServiceType == typeof(IRamshaEngine)));
        Assert.Single(services.Where(descriptor => descriptor.ServiceType == typeof(IExternalRamshaEngine)));
        Assert.Single(services.Where(descriptor => descriptor.ServiceType == typeof(RamshaAsServiceEngine)));
        Assert.Equal(new[] { "first", "second" }, services.ExecutePreparedOptions<TrackedOptions>().Steps);
    }

    [Fact]
    public async Task Failed_host_phases_can_retry_without_repeating_completed_work()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Assert.Throws<InvalidOperationException>(() => services.AddRamsha(builder => builder.AddModule<FlakyRegistrationModule>()));
        var registration = services.GetSingletonInstance<FlakyRegistrationModule>();
        registration.Fail = false;
        var engine = await services.AddRamshaAsync(builder => builder.AddModule<FlakyRegistrationModule>());
        Assert.Equal(2, registration.Registrations);
        Assert.Equal(1, registration.Preparations);
        Assert.Equal(1, registration.Builds);
        Assert.Single(services.Where(descriptor => descriptor.ServiceType == typeof(FlakyRegistrationModule)));

        var buildServices = new ServiceCollection();
        buildServices.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Assert.Throws<Exception>(() => buildServices.AddRamsha(builder => builder.AddModule<FlakyBuildModule>()));
        var build = buildServices.GetSingletonInstance<FlakyBuildModule>();
        build.Fail = false;
        var retried = await buildServices.AddRamshaAsync(builder => builder.AddModule<FlakyBuildModule>());
        Assert.Equal(1, build.Registrations);
        Assert.Equal(1, build.Preparations);
        Assert.Equal(2, build.Builds);
        Assert.Single(retried.Modules);
        Assert.Single(buildServices.Where(descriptor => descriptor.ServiceType == typeof(FlakyBuildModule)));
    }

    [Fact]
    public void Host_loader_registers_explicit_instances_and_dependencies_once()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var root = new CountingRoot();
        var dependency = new CountingDependency();
        var loader = new RamshaAsServiceModuleLoader();

        var modules = loader.LoadModules(services, [root, dependency, root], NullLogger.Instance);

        Assert.Equal(2, modules.Length);
        Assert.Same(root, modules.Single(module => module.Type == typeof(CountingRoot)).Instance);
        Assert.Same(dependency, modules.Single(module => module.Type == typeof(CountingDependency)).Instance);
        Assert.Equal(1, root.Registrations);
        Assert.Equal(1, dependency.Registrations);
        Assert.Single(services.Where(descriptor => descriptor.ServiceType == typeof(CountingRoot)));
        Assert.Single(services.Where(descriptor => descriptor.ServiceType == typeof(CountingDependency)));
    }

    [Fact]
    public async Task Generic_async_factory_configures_the_engine_once()
    {
        var calls = 0;
        using var engine = await RamshaFactory.CreateAppAsync<RootModule>(options =>
        {
            calls++;
            options.AppName = "factory-test";
        });

        Assert.Equal(1, calls);
        Assert.Equal("factory-test", engine.ApplicationName);
        Assert.Equal(typeof(RootModule), engine.StartupModuleType);
        Assert.Equal(new[] { typeof(DependencyModule), typeof(RootModule) }, engine.Modules.Select(m => m.Type));
        var provider = engine.CreateServiceProvider();
        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrackedOptions>>().Value;
        Assert.Equal(["dep:build", "root:build"], options.Steps);
        await Assert.ThrowsAsync<RamshaException>(() => engine.ConfigureAsync());
    }

    [Fact]
    public void Pipeline_failure_aborts_at_the_entry_and_is_not_marked_applied()
    {
        var pipeline = new RamshaAppPipeline<List<string>>();
        var failure = new InvalidOperationException("startup failed");
        var fail = true;
        pipeline.Use("first", steps => steps.Add("first"));
        pipeline.Use("broken", steps =>
        {
            steps.Add("broken");
            if (fail)
            {
                throw failure;
            }
        });
        pipeline.Use("last", steps => steps.Add("last"));
        var steps = new List<string>();

        var error = Assert.Throws<InvalidOperationException>(() => pipeline.Apply(steps));

        Assert.Contains("broken", error.Message);
        Assert.Same(failure, error.InnerException);
        Assert.Equal(["first", "broken"], steps);
        fail = false;
        steps.Clear();
        pipeline.Apply(steps);
        pipeline.Apply(steps);
        Assert.Equal(["first", "broken", "last"], steps);
    }

    [Fact]
    public void Pipeline_condition_failures_abort_and_replacement_preserves_conditions_and_options()
    {
        var pipeline = new RamshaAppPipeline<List<string>>();
        var enabled = false;
        var failure = new InvalidOperationException("condition failed");
        pipeline.Use("guarded", steps => steps.Add("original"), new() { CanMove = false }, () => enabled);
        pipeline.Replace("guarded", "replacement", steps => steps.Add("replacement"));
        var steps = new List<string>();

        pipeline.Apply(steps);
        Assert.Empty(steps);
        var entry = Assert.Single(pipeline.GetEntries());
        Assert.False(entry.Options.CanMove);
        Assert.False(entry.Condition());
        enabled = true;
        Assert.True(entry.Condition());

        var failing = new RamshaAppPipeline<List<string>>();
        failing.Use("condition", steps => steps.Add("unexpected"), condition: () => throw failure);
        failing.Use("last", steps => steps.Add("last"));
        var error = Assert.Throws<InvalidOperationException>(() => failing.Apply(steps));
        Assert.Same(failure, error.InnerException);
        Assert.Contains("condition", error.Message);
        Assert.Empty(steps);
    }
}
