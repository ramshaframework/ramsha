using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore.Converters;
using Ramsha.UnitOfWork;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Ramsha module registering EF Core interceptors, global query filters, unit-of-work DbContext providers,
/// and the startup migration init hook.
/// </summary>
public class EntityFrameworkCoreModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<CommonDomainModule>()
            .DependsOn<UnitOfWorkModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddOptions<OrganizationDataOptions>();
        context.Services.AddTransient<CompanyOwnedInterceptor>();
        context.Services.AddTransient<BranchOwnedInterceptor>();
        context.Services.AddTransient<DomainEventToUnitOfWorkInterceptor>();
        context.Services.AddTransient<EntityCreationInterceptor>();
        context.Services.AddTransient<EntityModificationInterceptor>();
        context.Services.AddTransient<SoftDeleteInterceptor>();

        context.Services.Configure<GlobalQueryFilterOptions>(options =>
        {
            options.DefaultStates[typeof(ISoftDelete)] = new GlobalQueryFilterState(true);
        });

        context.Services.Configure<RamshaDbContextOptions>(options =>
        {
            options.PreConfigure(configurationContext =>
            {
                configurationContext
                    .DbContextOptions
                    .AddInterceptors(
                        configurationContext.ServiceProvider.GetRequiredService<CompanyOwnedInterceptor>(),
                        configurationContext.ServiceProvider.GetRequiredService<BranchOwnedInterceptor>(),
                        configurationContext.ServiceProvider.GetRequiredService<EntityCreationInterceptor>(),
                        configurationContext.ServiceProvider.GetRequiredService<EntityModificationInterceptor>(),
                        configurationContext.ServiceProvider.GetRequiredService<SoftDeleteInterceptor>(),
                        configurationContext.ServiceProvider.GetRequiredService<DomainEventToUnitOfWorkInterceptor>());
            });

            options.ConfigureDefaultConvention((_, builder) =>
            {
                builder.Properties<CurrencyCode>()
                    .HaveConversion<CurrencyCodeConverter, CurrencyCodeComparer>()
                    .HaveMaxLength(3);
            });
        });

        context.Services.AddSingleton(typeof(EFGlobalQueryFilterApplier<>));
        context.Services.AddTransient<IEfDbContextTypeProvider, EfDbContextTypeProvider>();
        context.Services.TryAddTransient(typeof(IDbContextProvider<>), typeof(UoWDbContextProvider<>));

        context.Services.Configure<RamshaHooksOptions>(options =>
        {
            options.InitHookContributors.Add<EntityFrameworkCoreInitHookContributor>();
        });
    }
}
