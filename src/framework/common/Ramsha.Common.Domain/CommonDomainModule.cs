using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Caching;
using Ramsha.Files;
using Ramsha.Localization;
using Ramsha.Settings;

namespace Ramsha.Common.Domain;

/// <summary>
/// Core domain module registering connection string resolution, global query filters,
/// and shared domain services.
/// </summary>
public class CommonDomainModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<CachingModule>()
            .DependsOn<LocalizationModule>()
            .DependsOn<AuthorizationModule>()
            .DependsOn<SettingsModule>()
            .DependsOn<FilesModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);

        context.PrepareOptions<TestDomainOptions>(options =>
        {
            options.Name = "domain";
        });
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        var testOptions = context.Services.ExecutePreparedOptions<TestDomainOptions>();

        context.Services.AddTransient<IConnectionStringResolver, DefaultConnectionStringResolver>();

        var config = context.Configuration;
        context.Services.Configure<ConnectionStringsOptions>(options =>
        {
            config.GetSection("ConnectionStrings").Bind(options.ConnectionStrings);
            options.Initialize();
        });
        context.Services.Configure<GlobalQueryFilterOptions>(config);

        context.Services.AddCommonDomainServices();
    }
}
