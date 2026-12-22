using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Organization.Contracts;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Organization.Settings;

/// <summary>
/// Optional bridge. Hosts explicitly install Organization and SettingsManagement roots/storage.
/// </summary>
public sealed class OrganizationSettingsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationContractsModule>().DependsOn<SettingsManagementApplicationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context) => context.Services.AddOrganizationSettingsServices();
}

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling Organization-Settings integration.
/// </summary>
public static class OrganizationSettingsBuilderExtensions
{
    /// <summary>Registers <see cref="OrganizationSettingsModule"/>.</summary>
    public static RamshaBuilder AddOrganizationSettings(this RamshaBuilder builder) => builder.AddModule<OrganizationSettingsModule>();
}

/// <summary>
/// DI registration helpers for company- and branch-scoped settings resolution and authorization.
/// </summary>
public static class OrganizationSettingsServiceCollectionExtensions
{
    private sealed class Registration;

    /// <summary>Registers organization setting resolvers, target providers, scope provider, and decorated authorizer.</summary>
    public static IServiceCollection AddOrganizationSettingsServices(this IServiceCollection services)
    {
        if (services.Any(x => x.ServiceType == typeof(Registration)))
        {
            return services;
        }

        services.AddSingleton(new Registration());
        services.TryAddTransient<CompanySettingValueResolver>();
        services.TryAddTransient<BranchSettingValueResolver>();
        services.TryAddTransient<CompanySettingManagerResolver>();
        services.TryAddTransient<BranchSettingManagerResolver>();
        services.TryAddScoped<OrganizationSettingsAccess>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISettingEffectiveScopeProvider, OrganizationSettingEffectiveScopeProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISettingManagementTargetProvider, CompanySettingTargetProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISettingManagementTargetProvider, BranchSettingTargetProvider>());
        services.TryAddTransient<OrganizationSettingsPermissionDefinitionProvider>();
        services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<OrganizationSettingsPermissionDefinitionProvider>());
        // Use concrete known anchors, not name substring matching; PostConfigure makes the
        // default U/G/C/M registrations independent of module registration order.
        services.PostConfigure<RamshaSettingsOptions>(o =>
        {
            InsertBefore<CompanySettingValueResolver, GlobalSettingValueResolver>(o.ValueResolvers, typeof(ConfigurationSettingValueResolver), typeof(MemorySettingValueResolver));
            InsertBefore<BranchSettingValueResolver, CompanySettingValueResolver>(o.ValueResolvers);
        });
        services.PostConfigure<SettingsManagementOptions>(o =>
        {
            InsertBefore<CompanySettingManagerResolver, GlobalSettingManagerResolver>(o.ManagerResolvers);
            InsertBefore<BranchSettingManagerResolver, CompanySettingManagerResolver>(o.ManagerResolvers);
        });
        DecorateAuthorizer(services);
        return services;
    }

    private static void InsertBefore<TResolver, TAnchor>(IList<Type> resolvers, params Type[] fallbackAnchors)
    {
        if (resolvers.Contains(typeof(TResolver)))
        {
            return;
        }

        var anchors = new[] { typeof(TAnchor) }.Concat(fallbackAnchors).ToArray();
        var index = Enumerable.Range(0, resolvers.Count).FirstOrDefault(i => anchors.Contains(resolvers[i]), -1);
        if (index < 0)
        {
            resolvers.Add(typeof(TResolver));
        }
        else
        {
            resolvers.Insert(index, typeof(TResolver));
        }
    }

    private static void DecorateAuthorizer(IServiceCollection services)
    {
        var previous = services.LastOrDefault(x => x.ServiceType == typeof(ISettingManagementAuthorizer) && !x.IsKeyedService)
            ?? throw new InvalidOperationException("Register SettingsManagement application services before Organization.Settings.");
        var key = new object();
        services.Remove(previous);
        if (previous.ImplementationInstance is { } instance)
        {
            services.Add(ServiceDescriptor.KeyedSingleton(typeof(ISettingManagementAuthorizer), key, instance));
        }
        else if (previous.ImplementationType is { } type)
        {
            services.Add(ServiceDescriptor.DescribeKeyed(typeof(ISettingManagementAuthorizer), key, type, previous.Lifetime));
        }
        else
        {
            services.Add(ServiceDescriptor.DescribeKeyed(
                typeof(ISettingManagementAuthorizer),
                key,
                (sp, _) => previous.ImplementationFactory!(sp),
                previous.Lifetime));
        }

        services.AddScoped<ISettingManagementAuthorizer>(sp => new OrganizationSettingManagementAuthorizer(
            sp.GetRequiredService<OrganizationSettingsAccess>(),
            sp.GetRequiredService<Ramsha.Common.Domain.ICurrentOrganization>(),
            sp.GetRequiredKeyedService<ISettingManagementAuthorizer>(key),
            previous.ImplementationType == typeof(SettingManagementAuthorizer)));
    }
}
