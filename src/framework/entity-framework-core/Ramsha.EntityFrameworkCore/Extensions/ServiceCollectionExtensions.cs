using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;

namespace Microsoft.Extensions.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRamshaDbContext(
    this IServiceCollection services,
    Type dbContextInterfaceType,
    Type dbContextType,
    Action<IDbContextRegistrationOptionsBaseBuilder>? optionsBuilder = null)
    {
        if (services == null)
            throw new ArgumentNullException(nameof(services));

        if (dbContextInterfaceType == null)
            throw new ArgumentNullException(nameof(dbContextInterfaceType));

        if (dbContextType == null)
            throw new ArgumentNullException(nameof(dbContextType));

        if (!typeof(IRamshaEFDbContext).IsAssignableFrom(dbContextInterfaceType))
            throw new ArgumentException($"{dbContextInterfaceType.Name} must implement IRamshaEFDbContext.", nameof(dbContextInterfaceType));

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

        services.TryAddScoped(dbContextOptionsType, sp =>
        {
            return createMethod.Invoke(null, new object?[] { sp });
        });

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

// Retained for source/binary compatibility. New options use the non-generic
// extension so the extension type does not partition EF's service-provider cache.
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
    public void ApplyServices(IServiceCollection services)
    {


    }

    public void Validate(IDbContextOptions options)
    {
    }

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
