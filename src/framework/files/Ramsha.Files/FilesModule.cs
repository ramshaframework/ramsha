using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Files;

/// <summary>
/// Ramsha module that registers file handling and local filesystem storage services.
/// </summary>
public class FilesModule : RamshaModule
{
    /// <summary>
    /// Registers <see cref="IFileHandler"/> and <see cref="IFileStorage"/> implementations in the DI container.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddTransient<IFileHandler, FileHandler>();
        context.Services.AddTransient<IFileStorage, LocalFileStorage>();
    }
}
