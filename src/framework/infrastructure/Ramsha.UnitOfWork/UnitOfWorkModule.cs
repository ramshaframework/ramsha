using Microsoft.Extensions.DependencyInjection;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.UnitOfWork;

/// <summary>
/// Ramsha module that registers the default unit-of-work manager, ambient accessor, and options.
/// </summary>
public class UnitOfWorkModule : RamshaModule
{
    /// <summary>
    /// Declares the dependency on <see cref="UnitOfWorkAbstractionsModule"/>.
    /// </summary>
    /// <param name="context">The module registration context.</param>
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<UnitOfWorkAbstractionsModule>();
    }

    /// <summary>
    /// Registers <see cref="IUnitOfWork"/>, <see cref="ICurrentUnitOfWork"/>, <see cref="IUnitOfWorkManager"/>,
    /// and enables <see cref="GlobalUnitOfWorkOptions"/>.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddScoped<UnitOfWork>();
        context.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<UnitOfWork>());

        context.Services.AddSingleton<ICurrentUnitOfWork, CurrentUnitOfWork>();
        context.Services.AddScoped<IUnitOfWorkManager, UnitOfWorkManager>();
        context.Services.AddSingleton<IUnitOfWorkOptions, UnitOfWorkOptions>();
        context.Configure<GlobalUnitOfWorkOptions>(options =>
        {
            options.IsEnabled = true;
        });
    }
}
