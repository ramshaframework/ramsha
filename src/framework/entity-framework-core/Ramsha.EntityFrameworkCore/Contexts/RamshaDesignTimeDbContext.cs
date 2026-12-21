using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Base EF Core <see cref="IDesignTimeDbContextFactory{TContext}"/> that bootstraps a Ramsha module
/// to resolve <typeparamref name="TContext"/> for tooling such as migrations.
/// </summary>
/// <typeparam name="TModule">The root Ramsha module to initialize.</typeparam>
/// <typeparam name="TContext">The EF Core DbContext type to create.</typeparam>
public abstract class RamshaDesignTimeDbContext<TModule, TContext> : IDesignTimeDbContextFactory<TContext>
    where TModule : RamshaModule
    where TContext : DbContext
{
    /// <inheritdoc />
    public virtual TContext CreateDbContext(string[] args)
    {
        return AsyncHelper.RunSync(() => CreateDbContextAsync(args));
    }

    /// <summary>
    /// Asynchronously creates and initializes the Ramsha application to resolve <typeparamref name="TContext"/>.
    /// </summary>
    protected virtual async Task<TContext> CreateDbContextAsync(string[] args)
    {
        var application = await RamshaFactory.CreateAppAsync<TModule>(options =>
        {
            options.Services.ReplaceConfiguration(BuildConfiguration());
            ConfigureServices(options.Services);
        });

        await application.Initialize();

        return application.ServiceProvider.GetRequiredService<TContext>();
    }

    /// <summary>
    /// Override to customize service registrations before initializing the design-time application.
    /// </summary>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <summary>
    /// Builds the configuration root used during design-time DbContext creation.
    /// </summary>
    protected virtual IConfigurationRoot BuildConfiguration()
    {
        return ConfigurationHelper.BuildConfiguration();
    }
}
