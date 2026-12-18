using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;

namespace Ramsha.Tests;

public class EntityFrameworkServiceProviderTests
{
    [Fact]
    public void Many_context_types_share_internal_services_but_keep_separate_models()
    {
        using var services = CreateServices();
        // Twenty-five distinct closed context types reproduce a modular ERP's
        // startup. Do not suppress the warning or disable provider caching.
        Type[] markers = [
            typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort),
            typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float),
            typeof(double), typeof(decimal), typeof(char), typeof(string), typeof(Guid),
            typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan), typeof(DateOnly),
            typeof(TimeOnly), typeof(object), typeof(Uri), typeof(Version),
            typeof(byte[]), typeof(int[])
        ];
        var observations = new List<Observation>();
        var read = typeof(EntityFrameworkServiceProviderTests)
            .GetMethod(nameof(ReadContext), BindingFlags.NonPublic | BindingFlags.Static)!;

        foreach (var marker in markers)
        {
            using var scope = services.CreateScope();
            observations.Add((Observation)read.MakeGenericMethod(marker)
                .Invoke(null, [scope.ServiceProvider])!);
        }

        foreach (var observation in observations)
            Assert.Same(observations[0].Source, observation.Source);
        Assert.Equal(markers.Length, observations.Select(x => x.Model).Distinct().Count());
    }

    [Fact]
    public void Repeated_context_creation_across_scopes_reuses_internal_services()
    {
        using var services = CreateServices();
        IModelSource? source = null;
        IModel? model = null;
        for (var i = 0; i < 30; i++)
        {
            using var scope = services.CreateScope();
            var observation = ReadContext<int>(scope.ServiceProvider);
            source ??= observation.Source;
            model ??= observation.Model;
            Assert.Same(source, observation.Source);
            Assert.Same(model, observation.Model);
        }
    }

    [Fact]
    public void Different_EF_service_configuration_is_not_forced_to_share_a_provider()
    {
        using var services = CreateServices();
        using var scope = services.CreateScope();
        var ordinary = ReadContext<int>(scope.ServiceProvider);
        var options = new DbContextOptionsBuilder<TestContext<int>>(
            RamshaDbContextOptionsFactory.Create<TestContext<int>>(scope.ServiceProvider))
            .ReplaceService<IModelSource, AlternateModelSource>().Options;
        using var db = new TestContext<int>(options) { ServiceProvider = scope.ServiceProvider };

        Assert.IsType<AlternateModelSource>(db.GetService<IModelSource>());
        Assert.NotSame(ordinary.Source, db.GetService<IModelSource>());
    }

    [Fact]
    public void Existing_registration_API_adds_one_context_independent_extension()
    {
        var builder = new DbContextOptionsBuilder();
        Assert.Same(builder, builder.AddAbpDbContextOptionsExtension<TestContext<int>>());
        builder.AddAbpDbContextOptionsExtension<TestContext<string>>();
        var extension = Assert.Single(builder.Options.Extensions);
        Assert.IsType<RamshaDbContextOptionsExtension>(extension);

        // The public generic type is still constructible and implements EF's
        // extension contract. Its metadata is no longer closed over TDbContext.
        IDbContextOptionsExtension legacy = new RamshaDbContextOptionsExtension<TestContext<int>>();
        IDbContextOptionsExtension other = new RamshaDbContextOptionsExtension<TestContext<string>>();
        Assert.Equal(extension.Info.GetServiceProviderHashCode(), legacy.Info.GetServiceProviderHashCode());
        Assert.True(extension.Info.ShouldUseSameServiceProvider(legacy.Info));
        Assert.True(legacy.Info.ShouldUseSameServiceProvider(other.Info));
    }

    private static ServiceProvider CreateServices()
    {
        var connectionStrings = new Mock<IConnectionStringResolver>();
        connectionStrings.Setup(x => x.Resolve(It.IsAny<string?>()))
            .Returns("Data Source=:memory:");
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(connectionStrings.Object)
            .Configure<RamshaDbContextOptions>(options => options.Configure(context =>
                context.DbContextOptions.UseSqlite(context.ConnectionString)
                    .ConfigureWarnings(w => w.Throw(CoreEventId.ManyServiceProvidersCreatedWarning))))
            .BuildServiceProvider();
    }

    private static Observation ReadContext<TMarker>(IServiceProvider services)
    {
        var options = RamshaDbContextOptionsFactory.Create<TestContext<TMarker>>(services);
        using var db = new TestContext<TMarker>(options) { ServiceProvider = services };
        var entity = db.Model.FindEntityType(typeof(Row))!;
        Assert.Equal(typeof(TMarker).FullName, entity.GetTableName());
        return new(db.GetService<IModelSource>(), db.Model);
    }

    private sealed record Observation(IModelSource Source, IModel Model);

    public sealed class TestContext<TMarker>(DbContextOptions<TestContext<TMarker>> options)
        : RamshaEFDbContext<TestContext<TMarker>>(options)
    {
        // Use the actual Ramsha options factory/OnConfiguring path, but keep the
        // model independent of unrelated ERP filters and domain services.
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().ToTable(typeof(TMarker).FullName!);
    }

    public sealed class Row
    {
        public int Id { get; set; }
    }

    public sealed class AlternateModelSource(ModelSourceDependencies dependencies)
        : ModelSource(dependencies);
}
