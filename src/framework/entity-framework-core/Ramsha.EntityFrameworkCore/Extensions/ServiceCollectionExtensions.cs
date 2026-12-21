using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering Ramsha EF Core DbContexts and their repositories and query filters.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers a Ramsha EF Core DbContext by runtime interface and concrete types.
    /// </summary>
    /// <param name="services">The DI service collection.</param>
    /// <param name="dbContextInterfaceType">The DbContext interface type implementing <see cref="IRamshaEFDbContext"/>.</param>
    /// <param name="dbContextType">The concrete DbContext implementation type.</param>
    /// <param name="optionsBuilder">Optional callback to configure repositories, replacements, and query filters.</param>
    public static IServiceCollection AddRamshaDbContext(
        this IServiceCollection services,
        Type dbContextInterfaceType,
        Type dbContextType,
        Action<IDbContextRegistrationOptionsBaseBuilder>? optionsBuilder = null)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (dbContextInterfaceType == null)
        {
            throw new ArgumentNullException(nameof(dbContextInterfaceType));
        }

        if (dbContextType == null)
        {
            throw new ArgumentNullException(nameof(dbContextType));
        }

        if (!typeof(IRamshaEFDbContext).IsAssignableFrom(dbContextInterfaceType))
        {
            throw new ArgumentException($"{dbContextInterfaceType.Name} must implement IRamshaEFDbContext.", nameof(dbContextInterfaceType));
        }

        services.AddMemoryCache();

        services.TryAddScoped(dbContextType, sp => sp.CreateInstanceWithPropInjection(dbContextType));

        services.AddScoped(dbContextInterfaceType, sp => sp.GetRequiredService(dbContextType));
        services.AddScoped(typeof(IRamshaEFDbContext), sp => sp.GetRequiredService(dbContextType));
        services.AddScoped(typeof(IEFDbContext), sp => sp.GetRequiredService(dbContextType));

        var options = new EfDbContextRegistrationOptions(dbContextType, services);

        optionsBuilder?.Invoke(options);

        var createMethod = typeof(RamshaDbContextOptionsFactory)
            .GetMethod(nameof(RamshaDbContextOptionsFactory.Create))!
            .MakeGenericMethod(dbContextType);

        var dbContextOptionsType = typeof(DbContextOptions<>).MakeGenericType(dbContextType);

        services.TryAddScoped(dbContextOptionsType, sp => createMethod.Invoke(null, new object?[] { sp }));

        services.AddScoped(dbContextInterfaceType, sp => sp.GetRequiredService(dbContextType));

        foreach (var entry in options.ReplacedDbContextTypes)
        {
            var originalDbContextType = entry.Key;
            var targetDbContextType = entry.Value ?? dbContextType;

            services.Replace(ServiceDescriptor.Scoped(originalDbContextType, sp =>
            {
                var provider = sp.GetRequiredService<IEfDbContextTypeProvider>();
                var resolvedType = provider.GetDbContextType(originalDbContextType);
                return sp.GetRequiredService(resolvedType);
            }));

            services.Configure<RamshaDbContextOptions>(opts =>
            {
                opts.DbContextReplacements[originalDbContextType] = targetDbContextType;
            });
        }

        new EfRepositoryRegistrar(options).AddRepositories();
        new EFGlobalQueryFilterRegistrar(options).RegisterFilters();

        return services;
    }

    /// <summary>
    /// Registers a Ramsha EF Core DbContext along with its interface abstraction.
    /// </summary>
    /// <typeparam name="TDbContextInterface">The DbContext interface type.</typeparam>
    /// <typeparam name="TDbContext">The concrete DbContext type.</typeparam>
    /// <param name="services">The DI service collection.</param>
    /// <param name="optionsBuilder">Optional callback to configure repositories, replacements, and query filters.</param>
    public static IServiceCollection AddRamshaDbContext<TDbContextInterface, TDbContext>(
        this IServiceCollection services,
        Action<IDbContextRegistrationOptionsBaseBuilder>? optionsBuilder = null)
        where TDbContextInterface : class, IRamshaEFDbContext
        where TDbContext : RamshaEFDbContext<TDbContext>, TDbContextInterface
    {
        services.AddMemoryCache();

        services.TryAddScoped(sp => sp.CreateInstanceWithPropInjection<TDbContext>());

        services.AddScoped<TDbContextInterface>(sp => sp.GetRequiredService<TDbContext>());
        services.AddScoped<IRamshaEFDbContext>(sp => sp.GetRequiredService<TDbContext>());
        services.AddScoped<IEFDbContext>(sp => sp.GetRequiredService<TDbContext>());

        var options = new EfDbContextRegistrationOptions(typeof(TDbContext), services);

        optionsBuilder?.Invoke(options);
        services.TryAddScoped(RamshaDbContextOptionsFactory.Create<TDbContext>);

        foreach (var entry in options.ReplacedDbContextTypes)
        {
            var originalDbContextType = entry.Key;
            var targetDbContextType = entry.Value ?? typeof(TDbContext);

            services.Replace(ServiceDescriptor.Scoped(originalDbContextType, sp =>
            {
                var dbContextType = sp.GetRequiredService<IEfDbContextTypeProvider>().GetDbContextType(originalDbContextType);
                return sp.GetRequiredService(dbContextType);
            }));

            services.Configure<RamshaDbContextOptions>(opts =>
            {
                opts.DbContextReplacements[originalDbContextType] = targetDbContextType;
            });
        }

        new EfRepositoryRegistrar(options).AddRepositories();
        new EFGlobalQueryFilterRegistrar(options).RegisterFilters();

        return services;
    }

    /// <summary>
    /// Registers a concrete Ramsha EF Core DbContext.
    /// </summary>
    /// <typeparam name="TDbContext">The concrete DbContext type.</typeparam>
    /// <param name="services">The DI service collection.</param>
    /// <param name="optionsBuilder">Optional callback to configure repositories, replacements, and query filters.</param>
    public static IServiceCollection AddRamshaDbContext<TDbContext>(
        this IServiceCollection services,
        Action<IDbContextRegistrationOptionsBaseBuilder>? optionsBuilder = null)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        services.AddMemoryCache();

        services.TryAddScoped(sp => sp.CreateInstanceWithPropInjection<TDbContext>());

        services.AddScoped<IRamshaEFDbContext>(sp => sp.GetRequiredService<TDbContext>());
        services.AddScoped<IEFDbContext>(sp => sp.GetRequiredService<TDbContext>());

        var options = new EfDbContextRegistrationOptions(typeof(TDbContext), services);

        optionsBuilder?.Invoke(options);
        services.TryAddScoped(RamshaDbContextOptionsFactory.Create<TDbContext>);

        foreach (var entry in options.ReplacedDbContextTypes)
        {
            var originalDbContextType = entry.Key;
            var targetDbContextType = entry.Value ?? typeof(TDbContext);

            services.Replace(ServiceDescriptor.Scoped(originalDbContextType, sp =>
            {
                var dbContextType = sp.GetRequiredService<IEfDbContextTypeProvider>().GetDbContextType(originalDbContextType);
                return sp.GetRequiredService(dbContextType);
            }));

            services.Configure<RamshaDbContextOptions>(opts =>
            {
                opts.DbContextReplacements[originalDbContextType] = targetDbContextType;
            });
        }

        new EfRepositoryRegistrar(options).AddRepositories();
        new EFGlobalQueryFilterRegistrar(options).RegisterFilters();

        return services;
    }
}

/// <summary>
/// Retained for source/binary compatibility. New options use the non-generic
/// extension so the extension type does not partition EF's service-provider cache.
/// </summary>
/// <typeparam name="TDbContext">The DbContext type.</typeparam>
public class RamshaDbContextOptionsExtension<TDbContext> : RamshaDbContextOptionsExtension
    where TDbContext : RamshaEFDbContext<TDbContext>
{
}

/// <summary>
/// Context-independent marker; context-specific models remain isolated by EF's
/// model cache, not by creating a separate internal service provider per context.
/// </summary>
public class RamshaDbContextOptionsExtension : IDbContextOptionsExtension
{
    /// <inheritdoc />
    public void ApplyServices(IServiceCollection services)
    {
    }

    /// <inheritdoc />
    public void Validate(IDbContextOptions options)
    {
    }

    /// <inheritdoc />
    public DbContextOptionsExtensionInfo Info => new RamshaOptionsExtensionInfo(this);

    private class RamshaOptionsExtensionInfo : DbContextOptionsExtensionInfo
    {
        public RamshaOptionsExtensionInfo(IDbContextOptionsExtension extension)
            : base(extension)
        {
        }

        public override bool IsDatabaseProvider => false;

        public override int GetServiceProviderHashCode()
        {
            return 0;
        }

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other)
        {
            return other is RamshaOptionsExtensionInfo;
        }

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
        {
        }

        public override string LogFragment => "RamshaOptionsExtension";
    }
}
